using System;
using System.Reflection;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Perception.Randomization.Scenarios;
using UnityEngine.Perception.Randomization.Samplers;
using UnityEngine.Perception.Randomization.Parameters;
using UnityEngine.Perception.GroundTruth;

namespace UnityEngine.Perception.Randomization.Randomizers
{
    /// <summary>
    /// TODO
    /// 
    /// </summary>
    [Serializable]
    [AddRandomizerMenu("Perception/Semisphere Sampler")]
    public class SemisphereSampler : Randomizer
    {
        // The camera to be placed on the semisphere-sampled points
        public GameObject perceptionCamera;

        /// <summary>
        /// The plane onto which randomly place the object
        /// </summary>
        public List<GameObject> planesObjectPlacement;
        private List<UniformSampler> samplersXobjectPlacement = new List<UniformSampler>();
        private List<UniformSampler> samplersZobjectPlacement = new List<UniformSampler>();

        // Once #sampled_points * #distances-1 iterations for the given object 
        // are executed, pass to the next object.
        // Therefore I have to count the iterations.
        private float iterationsCounter;
        
        private float iterationsPerObject;

        /// <summary>
        /// The list of prefabs from which to take one object at a time
        /// </summary>
        [Tooltip("The list of prefabs from which to take one object at a time.")]
        public CategoricalParameter<GameObject> prefabs;
        private GameObject m_Container;
        private UnityEngine.Perception.Randomization.Utilities.GameObjectOneWayCache m_GameObjectOneWayCache;

        private Vector3[] sampledPointsOnSemisphere = null;
        /// <summary>
        /// The number of evenly spaced points to sample on the upper-half semisphere surface.
        /// </summary>
        [Tooltip("The number of evenly spaced points to sample on the " +
                 "upper-half semisphere surface.")]
        public int pointsToSampleOnSemisphere = 300;

        /// <summary>
        /// Each semisphere-sampled point will be applied to each of these distances
        /// bins from the object center.
        /// A distance bin is the interval between two distances: e.g. given 
        /// distances 0.4 and 0.8 at every step a random number within this
        /// range is sampled and used as distance
        /// </summary>
        public float[] distances = new float[] { 0.4f, 0.6f, 0.8f, 1.0f, 1.2f, 1.7f, 2.5f};
        // There will be distances.Length-1 samplers
        private List<UniformSampler> distancesSamplers = new List<UniformSampler>();

        /// The sampler to get a sample float in range [0, 1]. This will be used
        /// to decide whether to rotate the z axis of the camera or not.
        private UniformSampler rotateZaxisSampler;
        /// <summary>
        /// A float value between 0 and 1. The higher the value, the more likely it is
        /// that the z axis of the camera will be rotated
        /// </summary>
        [Tooltip("A float value between 0 and 1. The higher the value, the more likely it is " +
                 "that the z axis of the camera will be rotated")]
        public float rotateZaxisThreshold = 0.2f;
        /// <summary>
        /// In case of rotating the z axis of the camera, the sampling range of values for the 
        /// z axis, as euler angles.
        /// </summary>
        private UniformSampler valueZaxisSampler = new UniformSampler(-90, 0);

        /// The sampler to get a sample float in range [0, 1]. This will be 
        /// used to decide whether to make the camera look at a sample point
        /// on the object or not
        private UniformSampler randomPointOnObjectSampler;
        /// <summary>
        /// A float value between 0 and 1. The higher the value, the more likely
        /// it is that the randomization to sample a random point on the object 
        /// (instead of the object center) will be applied.
        /// </summary>
        public float randomPointOnObjectThreshold = 0.2f;
        /// <summary>
        /// In case of sampling a random point on the object, the sampler to 
        /// sample the coordinates of the point 
        /// </summary>
        private UniformSampler value01RandomPointOnObjectSampler;

        /// The sampler to get a sample float in range [0, 1]. This will be used
        /// to decide whether to put the object upside down or not (applies only  
        /// to objects that it is reasonable to flip). 
        private UniformSampler samplerUpsideDown;
        /// <summary>
        /// A float value between 0 and 1. The higher the value, the more likely 
        /// it is that the object will be placed upside down (applies only to 
        /// objects that it is reasonable to flip.)
        /// </summary>
        [Tooltip("A float value between 0 and 1. The higher the value, the more likely " +
                 "it is that the object will be placed upside down (applies only to " +
                 "object which is reasonable to flip." )]
        public float upsideDownThreshold = 0.1f;
        private bool objInSceneUpsideDown = false;

        /// The sampler to get a sample float in range [0, 1]. This will be used
        /// to decide whether to apply a random material to the object or not.
        private UniformSampler samplerApplyMaterialObject;
        /// <summary>
        /// A float value between 0 and 1. The higher the value, the more likely it is
        /// that a random material will be applied to the object
        /// </summary>
        public float samplingRangeObjectMaterial;
        // We need to store the original material, such that 
        // at the end of each sequence we can restore it (if changed)
        private Material originalObjMaterial = null;
        /// <summary>
        /// The list of materials to sample and apply to target objects
        /// </summary>
        [Tooltip("The list of materials to sample and apply to target objects.")]
        public CategoricalParameter<Material> materialsObject;

        // Samplers for the objectmaterials (when applied to the object) to randomly 
        // change the metallic and smoothness properties (within a 
        // certain range of values) of the sampled material 
        private UniformSampler samplerObjectMetallicProperty;
        private UniformSampler samplerObjectSmoothnessProperty;
        private float objectMetallicBaseValue;
        private float objectSmoothnessBaseValue;

        // Values below will be read by PartsMetadataLabeler.cs
        // TODO maybe they can be removed from here, it is a very dirty solution
        [HideInInspector]
        public float curSphereDistance;
        [HideInInspector]
        public (float, float) curSphereDistanceRange;
        [HideInInspector]
        public Vector3 curSpherePointObjectFrame;   

        GameObject objInScene;


        private List<Vector3> getPointsOnSemisphere(int n)
        {
            // https://forum.unity.com/threads/evenly-distributed-points-on-a-surface-of-a-sphere.26138/
            List<Vector3> upts = new List<Vector3>();
            float inc = Mathf.PI * (3 - Mathf.Sqrt(5));
            float off = 2.0f / n;
            float x = 0;
            float y = 0;
            float z = 0;
            float r = 0;
            float phi = 0;

            for (var k = 0; k < n; k++)
            {
                y = k * off - 1 + (off / 2);
                r = Mathf.Sqrt(1 - y * y);
                phi = k * inc;
                x = Mathf.Cos(phi) * r;
                z = Mathf.Sin(phi) * r;

                // IMPORTANT: We consider only the upper-half semisphere, i.e. consider
                // only points having positive y component
                if (y > 0)
                    upts.Add(new Vector3(x, y, z));
            }
            return upts;
        }

        private void randomObjectMaterial(GameObject instance)
        {
            float sampledFloat = samplerApplyMaterialObject.Sample();
            if (sampledFloat < samplingRangeObjectMaterial)
            {
                Material sampledMaterial = materialsObject.Sample();
                
                if (objInScene.name.Contains("red_wood_block"))
                {
                    Transform childchild = objInScene.transform.Find("red_wood_block_pinch3").GetChild(0);
                    originalObjMaterial = childchild.GetComponent<Renderer>().material;
                    childchild.GetComponent<Renderer>().material = sampledMaterial;
                }
                else
                {
                    bool flag = false;
                    foreach (Transform child in instance.transform) 
                    {
                        Transform childchild = child.GetChild(0);
                        if (! flag)
                        {
                            originalObjMaterial = childchild.GetComponent<Renderer>().material;
                            flag = true;
                        }
                        childchild.GetComponent<Renderer>().material = sampledMaterial;
                    }         
                }

                // Modify the metallic and smoothness of the material
                float sampledMetallicValue = samplerObjectMetallicProperty.Sample();
                float sampledSmoothnessValue = samplerObjectSmoothnessProperty.Sample();
                sampledMaterial.SetFloat("_Metallic", 
                                         objectMetallicBaseValue + sampledMetallicValue);
                sampledMaterial.SetFloat("_Smoothness", 
                                         objectSmoothnessBaseValue + sampledSmoothnessValue);
            }
        }

        private void randomObjectPlacement(GameObject instanceToPlace)
        {
            int count = 0;
            int selectedI = -1;
            float sampleX = 0;
            float sampleZ = 0;
            for (int i = 0; i < planesObjectPlacement.Count; i++)
            {
                if (planesObjectPlacement[i].activeSelf)
                {
                    count++;
                    selectedI = i;
                    sampleX = samplersXobjectPlacement[i].Sample();
                    sampleZ = samplersZobjectPlacement[i].Sample();
                }
            }
            if (count != 1)
            {
                Debug.LogError("Something went wrong, there should be exactly " +
                               "one plane object placement active");
                // Stop execution
                UnityEditor.EditorApplication.isPlaying = false;
            }
            // Sample random point onto the plane..

            // Place the object onto the plane
            Vector3 instancePlacement = planesObjectPlacement[selectedI].transform.position 
                                        + new Vector3(sampleX, 0, sampleZ);
            instanceToPlace.transform.position = instancePlacement;
        }

        private void randomObjectUpsideDown(GameObject instanceToFlip)
        {

            if (instanceToFlip.name.Contains("obj_000009") ||
                instanceToFlip.name.Contains("obj_000002") ||
                instanceToFlip.name.Contains("obj_000014"))
            {
                if (samplerUpsideDown.Sample() < upsideDownThreshold)
                {
                    foreach (Transform childTransform in instanceToFlip.transform)
                    {
                        Transform childChildTransform = childTransform.Find("default");
                        Vector3 eulers = childChildTransform.rotation.eulerAngles;
                        childChildTransform.rotation = Quaternion.Euler(
                            eulers.x + 180.0f, eulers.y, eulers.z
                        );
                    }
                    objInSceneUpsideDown = true;
                }
            }
        }

        private void drawSphere(GameObject objInScene)
        {
            // Put the camera on the current sphere-sampled point
            Vector3 objCenter = get3DBBox(objInScene).center;
            int idxPoint;
            int idxDistance;
            Vector3 position;
            foreach (Vector3 spherePoint in sampledPointsOnSemisphere)
            {
                idxPoint = (int)(iterationsCounter % sampledPointsOnSemisphere.Length);
                idxDistance = (int)((iterationsCounter / sampledPointsOnSemisphere.Length) % distancesSamplers.Count);
                float dist = distancesSamplers[idxDistance].Sample();
                //float dist = distancesSamplers[idxDistance].minAllowed;
                position = objCenter + spherePoint * dist;
                Debug.DrawLine(objCenter, position);
            }
        }

        private void cameraPlacementOnSphereSampledPoint(GameObject objInScene)
        {
            Bounds objInSceneBounds = get3DBBox(objInScene);

            // Put the camera on the current sphere-sampled point
            Vector3 objCenter = objInSceneBounds.center;
            int idxPoint = (int)(iterationsCounter % sampledPointsOnSemisphere.Length);
            int idxDistance = (int)((iterationsCounter / sampledPointsOnSemisphere.Length) % distancesSamplers.Count);
            float dist = distancesSamplers[idxDistance].Sample();
            Vector3 cameraPosition = objCenter + sampledPointsOnSemisphere[idxPoint] * dist;
            perceptionCamera.transform.position = cameraPosition;

            // Values below will be read by PartsMetadataLabeler.cs
            curSphereDistance = dist;
            curSphereDistanceRange = (distancesSamplers[idxDistance].range.minimum, 
                                      distancesSamplers[idxDistance].range.maximum);
            curSpherePointObjectFrame = objInScene.transform.InverseTransformPoint(cameraPosition);

            if (randomPointOnObjectSampler.Sample() < randomPointOnObjectThreshold)
            {
                float range;
                float minValue;
                // Sample a random point on the 3d object bbox and make the camera look at it
                range = objInSceneBounds.extents.x * 2;
                minValue = - objInSceneBounds.extents.x;
                float sampleX = value01RandomPointOnObjectSampler.Sample() * range + minValue;

                range = objInSceneBounds.extents.y * 2;
                minValue = - objInSceneBounds.extents.y;
                float sampleY = value01RandomPointOnObjectSampler.Sample() * range + minValue;

                range = objInSceneBounds.extents.z * 2;
                minValue = - objInSceneBounds.extents.z;
                float sampleZ = value01RandomPointOnObjectSampler.Sample() * range + minValue;

                perceptionCamera.transform.LookAt(
                    objCenter + new Vector3(sampleX, sampleY, sampleZ));
            }
            else
            {
                // The camera looks at the object center
                perceptionCamera.transform.LookAt(objCenter);
            }

            // Sample whether to rotate the z axis of the camera or not
            if (rotateZaxisSampler.Sample() < rotateZaxisThreshold)
            {
                // Sample value of z axis
                Vector3 eulers = perceptionCamera.transform.rotation.eulerAngles;
                perceptionCamera.transform.rotation = Quaternion.Euler(
                    eulers.x, eulers.y, valueZaxisSampler.Sample()
                );
            }
        }

        protected override void OnAwake()
        {
            // The frame number at which we currently are during simulation
            iterationsCounter = 0.0f;

            // pointsToSampleOnSemisphere * 2 because half of the points will not be 
            // considered since we work on the upper-half semisphere. See getPointsOnSemisphere
            sampledPointsOnSemisphere = getPointsOnSemisphere(pointsToSampleOnSemisphere * 2).ToArray();
            Assert.AreEqual(sampledPointsOnSemisphere.Length, pointsToSampleOnSemisphere);

            Assert.IsTrue(distances.Length > 1);
            for (int i=1; i < distances.Length; i++)
            {
                distancesSamplers.Add(new UniformSampler(distances[i-1], distances[i]));
            }

            iterationsPerObject = sampledPointsOnSemisphere.Length * distancesSamplers.Count;

            // Get the plane ranges onto which randomly put the object
            float rangeXobject;
            float rangeZobject;
            foreach (GameObject planes in planesObjectPlacement)
            {
                rangeXobject = planes.GetComponent<Renderer>().bounds.extents.x;
                rangeZobject = planes.GetComponent<Renderer>().bounds.extents.z;
                samplersXobjectPlacement.Add(new UniformSampler(-rangeXobject, rangeXobject));
                samplersZobjectPlacement.Add(new UniformSampler(-rangeZobject, rangeZobject));
            }

            //thresholdYtable = planesObjectPlacement.transform.position.y;

            // Pool of prefabs
            m_Container = new GameObject("Foreground Object");
            m_Container.transform.parent = scenario.transform;
            m_GameObjectOneWayCache = new UnityEngine.Perception.Randomization.Utilities.GameObjectOneWayCache(
                m_Container.transform, 
                prefabs.categories.Select(element => element.Item1).ToArray(),
                this
            );

            FixedLengthScenario castedScenario = (FixedLengthScenario)scenario;
            int totalIterations = castedScenario.constants.iterationCount - castedScenario.constants.startIteration;
            if (prefabs.categories.Count * iterationsPerObject != totalIterations)   
            {
                Debug.LogError("Wrong value assigned in FixedLengthScenario for " +
                               "startIteration and iterationCount fields: " +
                               "there are " + prefabs.categories.Count + " objects, " +
                               "for each one " + sampledPointsOnSemisphere.Length + "*" + distancesSamplers.Count +
                               "=" + iterationsPerObject + " frames are generated, resulting in "
                               + prefabs.categories.Count * iterationsPerObject +
                               " frames. However, the number of iterations declared " +
                               "in FixedLengthScenario is " + totalIterations);
                // Stop execution
                UnityEditor.EditorApplication.isPlaying = false;
            }

            // For object which is reasonable to put upside down, 
            // this sampler is used to decide wheter to flip the object
            // or not (i.e., if the sampled value is above
            // the threshold, the object will be standing, otherwise upside down)
            samplerUpsideDown = new UniformSampler(0, 1);

            // The sampler to decide whether or not to sample a material.
            // If the sampled value is below this.samplingRangeMaterial then
            // a material will be sampled.
            samplerApplyMaterialObject = new UniformSampler(0, 1);
            // The samplers for the properties of the randomly sampled material
            samplerObjectMetallicProperty = new UniformSampler(0, 0.5f);
            samplerObjectSmoothnessProperty = new UniformSampler(0, 0.2f);
            objectMetallicBaseValue = 0.5f;
            objectSmoothnessBaseValue = 0.4f;

            // The sampler to decide whether or not to rotate the z axis of the camera
            rotateZaxisSampler = new UniformSampler(0, 1);

            randomPointOnObjectSampler = new UniformSampler(0, 1);
            value01RandomPointOnObjectSampler = new UniformSampler(0, 1);
        }

        void DrawBounds(Bounds b, float delay=0)
        {
            // bottom
            var p1 = new Vector3(b.min.x, b.min.y, b.min.z);
            var p2 = new Vector3(b.max.x, b.min.y, b.min.z);
            var p3 = new Vector3(b.max.x, b.min.y, b.max.z);
            var p4 = new Vector3(b.min.x, b.min.y, b.max.z);

            Debug.DrawLine(p1, p2, Color.blue, delay);
            Debug.DrawLine(p2, p3, Color.red, delay);
            Debug.DrawLine(p3, p4, Color.yellow, delay);
            Debug.DrawLine(p4, p1, Color.magenta, delay);

            // top
            var p5 = new Vector3(b.min.x, b.max.y, b.min.z);
            var p6 = new Vector3(b.max.x, b.max.y, b.min.z);
            var p7 = new Vector3(b.max.x, b.max.y, b.max.z);
            var p8 = new Vector3(b.min.x, b.max.y, b.max.z);

            Debug.DrawLine(p5, p6, Color.blue, delay);
            Debug.DrawLine(p6, p7, Color.red, delay);
            Debug.DrawLine(p7, p8, Color.yellow, delay);
            Debug.DrawLine(p8, p5, Color.magenta, delay);

            // sides
            Debug.DrawLine(p1, p5, Color.white, delay);
            Debug.DrawLine(p2, p6, Color.gray, delay);
            Debug.DrawLine(p3, p7, Color.green, delay);
            Debug.DrawLine(p4, p8, Color.cyan, delay);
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

        /// <summary>
        /// TODO
        /// 
        /// </summary>
        protected override void OnIterationStart()
        {
            // Get the current object or pass to the next one if the frames
            // of the current one are finished
            int idxObj = (int)(iterationsCounter / iterationsPerObject);
            objInScene = m_GameObjectOneWayCache.GetOrInstantiate(idxObj);

            randomObjectPlacement(objInScene);
            randomObjectUpsideDown(objInScene);
            randomObjectMaterial(objInScene);

            cameraPlacementOnSphereSampledPoint(objInScene);

            iterationsCounter++;

            if ((int)(iterationsCounter / iterationsPerObject) != (int)((iterationsCounter - 1) / iterationsPerObject) ||
                iterationsCounter == 0)
            {
                Debug.Log("[INFO] Generating frames for object: " + objInScene.name);
            }

            //drawSphere(objInScene);
            //DrawBounds(get3DBBox(objInScene));
        }

        protected override void OnUpdate()
        {
            var temp = perceptionCamera.GetComponent<PerceptionCamera>();
            temp.RequestCapture();
        }

        protected override void OnIterationEnd()
        {
            // Re-assign the original material to the object, if changed
            if (originalObjMaterial != null)
            {
                if (objInScene.name.Contains("red_wood_block"))
                {
                    Transform childchild = objInScene.transform.Find("red_wood_block_pinch3").GetChild(0);
                    childchild.GetComponent<Renderer>().material = originalObjMaterial;
                }
                else
                {
                    foreach (Transform child in objInScene.transform)
                    {
                        Transform childchild = child.GetChild(0);
                        childchild.GetComponent<Renderer>().material = originalObjMaterial;
                    }
                }
                
                originalObjMaterial = null;
            }

            if (objInSceneUpsideDown)
            {
                objInSceneUpsideDown = false;

                int idxObj = (int)((iterationsCounter - 1) / iterationsPerObject);
                GameObject objInScene = m_GameObjectOneWayCache.GetOrInstantiate(idxObj);
                foreach (Transform childTransform in objInScene.transform)
                {
                    Transform childChildTransform = childTransform.Find("default");
                    Vector3 eulers = childChildTransform.rotation.eulerAngles;
                    childChildTransform.rotation = Quaternion.Euler(
                        eulers.x - 180.0f, eulers.y, eulers.z
                    );
                }
            }

            // Deletes generated foreground object after each scenario iteration is complete
            m_GameObjectOneWayCache.ResetAllObjects();
        }

    }

}
