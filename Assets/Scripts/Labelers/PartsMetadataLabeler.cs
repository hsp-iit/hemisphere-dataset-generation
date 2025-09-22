using System;
using System.Reflection;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Perception.GroundTruth;
using UnityEngine.Perception.GroundTruth.DataModel;
using UnityEngine.Rendering;
using UnityEngine.Perception.Randomization.Scenarios;
using UnityEngine.Perception.Randomization.Randomizers;
using UnityEngine.Perception.Randomization.Samplers;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;


public class PartsMetadataLabeler : CameraLabeler
{
    public override string description => "Produces metadata about part to select the target one";
    public override string labelerId => "partsMetadata";
    protected override bool supportsVisualization => false;

    AnnotationDefinition partsMetadataAnnotationDefinition;

    private UniformSampler sampler01 = new UniformSampler(0, 1);

    /// <summary>
    /// The scenario from which to take the object currently in the scene.
    /// </summary>
    public ScenarioBase simulationScenario;

    /// <summary>
    /// The method to compute the camera to object part distance. Available options:
    /// - partCenter: the camera to the center object part distance is considered
    /// - partCluster: many points are sampled on the object part. The distance 
    ///                between the camera and each point is considered. The 
    ///                minimum camera to point distance is picked as camera to 
    ///                object part distance
    /// </summary>
    public string distanceMethod = "partCluster";

    public bool removeInvalidDexterousAreas;
    private Object2InvalidDexterousAreas object2invalidDexterousAreas;


    class PartsMetadataAnnotationDefinition : AnnotationDefinition
    {
        public PartsMetadataAnnotationDefinition(string id) : base(id) { }

        public override string modelType => "PartsMetadataAnnotationDefinition";
        public override string description => "Produces metadata about part to select the target one";
    }

    [Serializable]
    class PartsMetadataAnnotation : Annotation
    {
        public PartsMetadataValues values;
        public override bool IsValid() => true;

        public PartsMetadataAnnotation(AnnotationDefinition definition, 
                                       string sensorId, 
                                       PartsMetadataValues vals) : base(definition, sensorId)
        {
            this.values = vals;
        }

        public override void ToMessage(IMessageBuilder builder)
        {
            base.ToMessage(builder);

            builder.AddFloat("sphereDistance", this.values.sphereDistance);
            builder.AddFloat("sphereDistanceRangeMin", this.values.sphereDistanceRange.Item1);
            builder.AddFloat("sphereDistanceRangeMax", this.values.sphereDistanceRange.Item2);
            builder.AddFloatArray("spherePointObjectFrame", 
                MessageBuilderUtils.ToFloatVector(this.values.spherePointObjectFrame));

            builder.AddFloatArray("cameraPose.transl", 
                                  MessageBuilderUtils.ToFloatVector(this.values.cameraPose.position));
            builder.AddFloatArray("cameraPose.rot", 
                                  MessageBuilderUtils.ToFloatVector(this.values.cameraPose.rotation));
            builder.AddFloatArray("objectPose.transl", 
                                  MessageBuilderUtils.ToFloatVector(this.values.objectPose.position));
            builder.AddFloatArray("objectPose.rot", 
                                  MessageBuilderUtils.ToFloatVector(this.values.objectPose.rotation));

            foreach (KeyValuePair<string, float> elem in this.values.part2campartdist)
                builder.AddFloat("cam2partdist." + elem.Key, elem.Value);

            builder.AddString("minPartDist", this.values.minPartDist);
            builder.AddString("minPartDistIsValid", this.values.minPartDistIsValid.ToString());
        }
    }

    protected override void Setup()
    {
        this.partsMetadataAnnotationDefinition = 
            new PartsMetadataAnnotationDefinition("partsMetadata");
        DatasetCapture.RegisterAnnotationDefinition(
            this.partsMetadataAnnotationDefinition);

        if (removeInvalidDexterousAreas)
        {
            var deserializer = new DeserializerBuilder()
                    .WithNamingConvention(NullNamingConvention.Instance)
                    .Build();
            object2invalidDexterousAreas = 
                deserializer.Deserialize<Object2InvalidDexterousAreas>(
                    File.ReadAllText(
                        "Assets/Scripts/Labelers/object_2_invalid_dexterous_areas.yaml"
                    )
                );
        }
    }

    private struct PartsMetadataValues
    {
        public float sphereDistance;
        public (float, float) sphereDistanceRange;
        public Vector3 spherePointObjectFrame;
        public Transform cameraPose;
        public Transform objectPose;

        public Dictionary<string, float> part2campartdist;
        public string minPartDist;
        public bool minPartDistIsValid;


        public PartsMetadataValues(float sphereDistance, 
                                   (float, float) sphereDistanceRange,
                                   Vector3 spherePointObjectFrame,
                                   Transform cameraPose, 
                                   Transform objectPose,
                                   Dictionary<string, float> part2campartdist,
                                   string minPartDist,
                                   bool minPartDistIsValid)
        {
            this.sphereDistance = sphereDistance;
            this.sphereDistanceRange = sphereDistanceRange;
            this.spherePointObjectFrame = spherePointObjectFrame;
            this.cameraPose = cameraPose;
            this.objectPose = objectPose;
            this.part2campartdist = part2campartdist;
            this.minPartDist = minPartDist;
            this.minPartDistIsValid = minPartDistIsValid;
        }
    }

    private Bounds get3DBBox(GameObject objInScene)
    {
        Bounds b = new Bounds(new Vector3(0, 0, 0), new Vector3(1, 1, 1));
        foreach (var r in objInScene.GetComponentsInChildren<Renderer>())
        {
            if (String.Equals(b.ToString(), new Bounds(new Vector3(0, 0, 0), new Vector3(1, 1, 1)).ToString()))
                b = r.bounds;
            else
                b.Encapsulate(r.bounds);
        }
        return b;
    }

    protected override void OnBeginRendering(ScriptableRenderContext scriptableRenderContext)
    {
        var sensorHandle = perceptionCamera.SensorHandle;

        if (! sensorHandle.ShouldCaptureThisFrame)
            return;

        Transform cameraPose = perceptionCamera.transform;
        Vector3 cameraPosition = perceptionCamera.transform.position;

        // Find the object in the scene
        string OBJECTS_PARENT_NAME = "Foreground Object";
        Transform childTransf = simulationScenario.transform.Find(OBJECTS_PARENT_NAME);
        GameObject allObjsInCache = null;
        if (childTransf != null)
        {
            allObjsInCache = childTransf.gameObject;
        }
        else
        {
            throw new Exception("Child " + OBJECTS_PARENT_NAME + " not found in Simulation Scenario object");
        }
        int count = 0;
        GameObject objInScene = null;
        foreach (Transform tran in allObjsInCache.transform)
        {
            // Is there a cleaner way to check for which object is in view? (without affecting performance)
            if (tran.position.x != 10000 & tran.position.y != 0 & tran.position.z != 0)
            {
                count++;
                objInScene = tran.gameObject;
            }
        }
        if (count != 1)
        {
            throw new Exception("There must be one object in scene, but " + count + " were found");
        }

        Transform objectPose = objInScene.transform;

        // Compute camera 2 part distance...
        Dictionary<string, float> part2campartdist = new Dictionary<string, float>();
        float minDist = float.MaxValue;
        string minPartDist = "junk";
        if (String.Compare(distanceMethod, "partCenter") == 0)
        {
            foreach (Transform childTransform in objectPose)
            {
                string[] temp = childTransform.gameObject.name.Split("_");
                string partName = temp[temp.Length - 1];
                Vector3 partCenter = get3DBBox(
                    childTransform.Find("default").gameObject).center;
                float campartdist = Vector3.Distance(cameraPosition, partCenter);
                part2campartdist[partName] = campartdist;

                if (campartdist < minDist)
                {
                    minDist = campartdist;
                    minPartDist = partName;
                }
            }
        }
        else if (String.Compare(distanceMethod, "partCluster") == 0)
        {
            RaycastHit hitInfo;
            Vector3 pointOnPart = new Vector3(-1, -1, -1);
            Vector3 pointOnPartSurface = new Vector3(-1, -1, -1);
            string partName;
            foreach (Transform childTransform in objectPose)
            {
                string[] temp = childTransform.gameObject.name.Split("_");
                partName = temp[temp.Length - 1];

                if (String.Compare(partName, "objpart") == 0)
                {
                    continue;
                }

                Bounds partBounds = get3DBBox(childTransform.Find("default").gameObject);

                int countClusterPoints = 0;
                int NUMCLUSTERPOINTS = 300;
                int maxAttempts = (int) NUMCLUSTERPOINTS / 3;
                float range;
                float minValue;
                float sampledX; float sampledY; float sampledZ;
                float minDistance = float.MaxValue;
                float curDistance = float.MaxValue;
                while (countClusterPoints < NUMCLUSTERPOINTS && maxAttempts > 0)
                {
                    // sample points on the bbox surroinding the object part
                    range = partBounds.extents.x * 2;
                    minValue = - partBounds.extents.x;
                    sampledX = sampler01.Sample() * range + minValue;

                    range = partBounds.extents.y * 2;
                    minValue = - partBounds.extents.y;
                    sampledY = sampler01.Sample() * range + minValue;

                    range = partBounds.extents.z * 2;
                    minValue = - partBounds.extents.z;
                    sampledZ = sampler01.Sample() * range + minValue;

                    pointOnPart = partBounds.center 
                                  + new Vector3(sampledX, sampledY, sampledZ);

                    // we need to retrieve a point on the mesh surface of the
                    // object part. To do this, draw a ray from the camera
                    // to the sampled point above, if the ray hits the mesh
                    // we obtain our random point on the object surface

                    Physics.SyncTransforms();
                    if (Physics.Linecast(cameraPosition, pointOnPart, out hitInfo))
                    {
                        GameObject collidedObj = hitInfo.collider.gameObject;
                        if (collidedObj.transform.parent != null)
                        {
                            GameObject parentOfCollidedObj = collidedObj.transform.parent.gameObject;
                            if (parentOfCollidedObj.name.Contains(partName))
                            {
                                pointOnPartSurface = hitInfo.point;

                                curDistance = Vector3.Distance(cameraPosition, pointOnPartSurface);
                                if (curDistance < minDistance)
                                {
                                    minDistance = curDistance;
                                }

                                countClusterPoints++;
                                maxAttempts = (int) NUMCLUSTERPOINTS / 2;
                            }
                            else
                            {
                                maxAttempts--;
                            }
                        }
                        else
                        {
                            maxAttempts--;
                        }
                    }
                    else
                    {
                        maxAttempts--;
                    }
                }
                if (minDistance != float.MaxValue)
                {
                    part2campartdist[partName] = minDistance;
                }
            }
            foreach (KeyValuePair<string, float> elem in part2campartdist)
            {
                if (elem.Value < minDist)
                {
                    minDist = elem.Value;
                    minPartDist = elem.Key;
                }
            }
        }
        else
        {
            Debug.LogError("The distanceMethod " + distanceMethod + " is not " + 
                           " recognized. Available options are: [partCenter,partCluster].\n" +
                           "Stopping execution. . .");
            // Stop execution
            UnityEditor.EditorApplication.isPlaying = false;
        }

        // Fix by hand some cases
        if (objInScene.name.Contains("obj_000014") &&
            String.Compare(minPartDist, "powerno3-top") == 0)
        {
            Vector3 cameraPositionObjectFrame = objInScene.transform
                .InverseTransformPoint(cameraPosition);
            if (cameraPositionObjectFrame.x > 0.15 && cameraPositionObjectFrame.y < 0.25)
                minPartDist = "powerno3-right";
        }
        if (objInScene.name.Contains("033_spatula") &&
            (String.Compare(minPartDist, "lateralno3-left") == 0 || 
             String.Compare(minPartDist, "lateralno3-right") == 0  ) )
        {
            Vector3 cameraPositionObjectFrame = objInScene.transform
                .InverseTransformPoint(cameraPosition);
            if (cameraPositionObjectFrame.x > -0.15 && cameraPositionObjectFrame.x < 0.15) 
                minPartDist = "pinchno3";
        }

        float sphereDistance = -1;
        (float, float) sphereDistanceRange = (-1, -1);
        Vector3 spherePointObjectFrame = new Vector3(-1.0f, -1.0f, -1.0f);
        count = 0;  
        foreach (Randomizer rand in simulationScenario.randomizers)
        {
            // not cool to check in such a way... =)
            if (rand.ToString().Contains("SemisphereSampler"))
            {
                count++;
            
                sphereDistance = ((SemisphereSampler) rand).curSphereDistance;
                sphereDistanceRange = ((SemisphereSampler) rand).curSphereDistanceRange;
                sphereDistanceRange = ((SemisphereSampler) rand).curSphereDistanceRange;
                spherePointObjectFrame = ((SemisphereSampler) rand).curSpherePointObjectFrame;
            }
        }
        if (count != 1)
        {
            throw new Exception("There is no SemisphereSampler in the object: " + simulationScenario.ToString());
        }

        // When the distance is greater than the threshold there is no target 
        // part selected (i.e. minPartDistIsValid=false) since we are too far
        // from the object.
        bool minPartDistIsValid = true;
        float DISTANCETHRESHOLD = 1.2f;
        if (sphereDistance > DISTANCETHRESHOLD)
        {
            minPartDistIsValid = false;
        }
        else if (removeInvalidDexterousAreas)
        {
            // get the invalid dexterous areas of the object
            string objInSceneName = objInScene.name.Replace(" (Clone)", "");
            objInSceneName = objInSceneName.Replace("(Clone)", "");
            if (! objInSceneName.StartsWith("obj_"))
                objInSceneName = "obj_" + objInSceneName;
            List<ObjectSpecs> areas = (List<ObjectSpecs>) object2invalidDexterousAreas.GetType().
                GetProperty(objInSceneName).GetValue(object2invalidDexterousAreas, null);

            foreach (ObjectSpecs ar in areas)
            {
                if (String.Compare(ar.grasp, minPartDist) != 0)
                    continue;

                bool cond = true;
                if (String.Compare(ar.x, "empty") != 0)
                    if (String.Compare(ar.x, "+") == 0)
                        cond = cond && spherePointObjectFrame.x > 0;
                    else
                        cond = cond && spherePointObjectFrame.x < 0;
                if (String.Compare(ar.y, "empty") != 0)
                    if (String.Compare(ar.y, "+") == 0)
                        cond = cond && spherePointObjectFrame.y > 0;
                    else
                        cond = cond && spherePointObjectFrame.y < 0;
                if (String.Compare(ar.z, "empty") != 0)
                    if (String.Compare(ar.z, "+") == 0)
                        cond = cond && spherePointObjectFrame.z > 0;
                    else
                        cond = cond && spherePointObjectFrame.z < 0;
                if (cond)
                {
                    minPartDistIsValid = false;
                    break;
                }
            }
        }

        PartsMetadataValues vals = new PartsMetadataValues(sphereDistance,
                                                           sphereDistanceRange,
                                                           spherePointObjectFrame,
                                                           cameraPose,
                                                           objectPose,
                                                           part2campartdist,
                                                           minPartDist,
                                                           minPartDistIsValid);
        PartsMetadataAnnotation annotation = new PartsMetadataAnnotation(
            this.partsMetadataAnnotationDefinition, sensorHandle.Id, vals);
        sensorHandle.ReportAnnotation(
            this.partsMetadataAnnotationDefinition, annotation);
    }
}
