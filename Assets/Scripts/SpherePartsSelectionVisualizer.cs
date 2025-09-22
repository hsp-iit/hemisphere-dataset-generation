using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Perception.Randomization.Samplers;


public class SpherePartsSelectionVisualizer : MonoBehaviour
{
    private Vector3[] sampledPointsOnSphere = null;
    public int pointsToSampleOnSphere = 100;
    public float distance = 0.4f;
    //public float distance = 0.8f;
    //public float distance = 1.2f;
    //public float distance = 1.7f;
    //public float distance = 2.5f;

    private Dictionary<string, Color> part2color = new Dictionary<string, Color>();
    private List<Color> colors = new List<Color>() {Color.red, Color.green, Color.yellow, Color.white, Color.black, Color.magenta};
    
    public bool showPartsStats = true;

    public bool removeObjPart = true;
    
    // TODO: maybe not necessary to be a class attribute
    private Dictionary<string, int> part2count = new Dictionary<string, int>();

    /// <summary>
    /// Available options: [partCenter, partCluster] 
    /// partCenter: the camera to the center of the part distance is computed. 
    ///             The part having the smallest distance is chosen
    /// partCluster: a cluster of points is sampled for each part. 
    ///              The part having the minimum camera-point distance is chosen.
    /// </summary>
    public string distanceMethod = "partCenter";
    //public string distanceMethod = "partCluster"
    /// <summary>
    /// The number of points to sample for each object part. 
    /// Used only when distanaceMethod==partCluster
    /// <summary>
    public int numClusterPoints = 200;

    private float elapsedTime = 0;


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

    private List<Vector3> getPointsOnSphere(int n)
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

            // We consider only the upper-half semisphere, i.e. consider
            // objects having only positive y component
            if (y > 0)
                upts.Add(new Vector3(x, y, z));
        }
        return upts;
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

    private void DrawBoundsObjectsParts()
    {
        foreach (Transform childTransform in transform)
            DrawBounds(get3DBBox(childTransform.Find("default").gameObject));
    }

    // Start is called before the first frame update
    void Start()
    {
        sampledPointsOnSphere = getPointsOnSphere(pointsToSampleOnSphere * 2).ToArray();
        Assert.AreEqual(sampledPointsOnSphere.Length, pointsToSampleOnSphere);

        string partName;
        int count = 0;
        foreach (Transform childTransform in transform)
        {
            string[] temp = childTransform.gameObject.name.Split("_");
            partName = temp[temp.Length - 1];
            part2color.Add(partName, colors[count]);

            Debug.Log(partName + "   " + colors[count]);

            count++;
        }
    }

    void partCenterComputation()
    {
        // STEP 1: get the position of each part center
        Dictionary<string, Vector3> part2position = new Dictionary<string, Vector3>();
        string partName;
        foreach (Transform childTransform in transform)
        {
            string[] temp = childTransform.gameObject.name.Split("_");
            partName = temp[temp.Length - 1];

            if (String.Compare(partName, "objpart") != 0 || ! removeObjPart)
            {
                Vector3 partCenter = get3DBBox(
                    childTransform.Find("default").gameObject).center;
                part2position.Add(partName, partCenter);
            }
        }

        if (showPartsStats)
        {
            foreach (KeyValuePair<string, Vector3> elem in part2position)
                part2count[elem.Key] = 0;
        }

        // STEP 2: compute the distance between the camera and each part center,
        //         pick the closest one
        Vector3 objCenter = get3DBBox(gameObject).center;
        Vector3 cameraPosition;
        float minDistance;
        float curDistance;
        Color c = Color.black;
        string selectedPart = "";
        foreach (Vector3 spherePoint in sampledPointsOnSphere)
        {
            cameraPosition = objCenter + spherePoint * distance;

            minDistance = float.MaxValue;
            c = Color.black;
            foreach (KeyValuePair<string, Vector3> elem in part2position)
            {
                curDistance = Vector3.Distance(elem.Value, cameraPosition);
                if (curDistance < minDistance)
                {
                    minDistance = curDistance;
                    c = part2color[elem.Key];
                    selectedPart = elem.Key;
                }

            }

            if (showPartsStats)
            {
                part2count[selectedPart] += 1;
            }

            Debug.DrawLine(objCenter, cameraPosition, c);
        }

        if (showPartsStats)
        {
            foreach (KeyValuePair<string, int> elem in part2count)
                Debug.Log("[" + distanceMethod + "]   " + elem.Key + "   " + elem.Value);
        }
        showPartsStats = false;

        //DrawBounds(get3DBBox(gameObject));
        //DrawBoundsObjectsParts();
    }

    void partClusterComputation()
    {
        if (showPartsStats)
        {
            foreach (KeyValuePair<string, Color> elem in part2color)
                part2count[elem.Key] = 0;
        }

        Vector3 objCenter = get3DBBox(gameObject).center;
        Vector3 cameraPosition = new Vector3(-1, -1, -1);

        foreach (Vector3 spherePoint in sampledPointsOnSphere)
        {
            cameraPosition = objCenter + spherePoint * distance;

            Dictionary<string, Vector3> part2minPosition = new Dictionary<string, Vector3>();

            string partName;
            System.Random rand = new System.Random();
            double range;
            double minValue;
            float sampledX; float sampledY; float sampledZ;
            Vector3 pointOnPart = new Vector3(-1, -1, -1);
            Vector3 pointOnPartSurface = new Vector3(-1, -1, -1);
            RaycastHit hitInfo;
            foreach (Transform childTransform in transform)
            {
                string[] temp = childTransform.gameObject.name.Split("_");
                partName = temp[temp.Length - 1];
                if (String.Compare(partName, "objpart") != 0 || ! removeObjPart)
                {
                    Bounds partBounds = get3DBBox(childTransform.Find("default").gameObject);

                    int countClusterPoints = 0;
                    int maxAttempts = (int) numClusterPoints / 2;
                    float minDistance = float.MaxValue;
                    Vector3 minDistancePoint = new Vector3(-1, -1, -1);
                    float curDistance = float.MaxValue;
                    while (countClusterPoints < numClusterPoints && maxAttempts > 0)
                    {
                        // sample points on the bbox surroinding the object part
                        range = partBounds.extents.x * 2;
                        minValue = - partBounds.extents.x;
                        sampledX = (float) (rand.NextDouble() * range + minValue);

                        range = partBounds.extents.y * 2;
                        minValue = - partBounds.extents.y;
                        sampledY = (float) (rand.NextDouble() * range + minValue);

                        range = partBounds.extents.z * 2;
                        minValue = - partBounds.extents.z;
                        sampledZ = (float) (rand.NextDouble() * range + minValue);

                        pointOnPart = partBounds.center 
                                    + new Vector3(sampledX, sampledY, sampledZ);

                        // we need to retrieve a point on the mesh surface of the
                        // object part. To do this, draw a ray from the camera
                        // to the sampled point above, if the ray hits the mesh
                        // we obtain our random point on the object surface

                        if (Physics.Linecast(cameraPosition, pointOnPart, out hitInfo))
                        {
                            GameObject collidedObj = hitInfo.collider.gameObject;
                            GameObject parentOfCollidedObj = collidedObj.transform.parent.gameObject;
                            if (parentOfCollidedObj.name.Contains(partName))
                            {
                                pointOnPartSurface = hitInfo.point;

                                curDistance = Vector3.Distance(cameraPosition, pointOnPartSurface);
                                if (curDistance < minDistance)
                                {
                                    minDistance = curDistance;
                                    minDistancePoint = pointOnPartSurface;
                                }

                                countClusterPoints++;
                                maxAttempts = (int) numClusterPoints / 2;
                            }
                            else
                            {
                                maxAttempts--;
                            }
                            
                        }
                        else{
                            maxAttempts--;
                        }
                        //if (maxAttempts == 0)
                        //    Debug.Log("no collision found for " + partName " since it is occluded.");
                    }
                    
                    if (minDistance != float.MaxValue)
                    {
                        part2minPosition.Add(partName, minDistancePoint);
                    }
                }
            }

            float minDistanceCam2Part = float.MaxValue;
            float curDistanceCam2Part = float.MaxValue;
            string partMinDistance = "junk";
            foreach (KeyValuePair<string, Vector3> elem in part2minPosition)
            {
                curDistanceCam2Part = Vector3.Distance(cameraPosition, elem.Value);
                if (curDistanceCam2Part < minDistanceCam2Part)
                {
                    minDistanceCam2Part = curDistanceCam2Part;
                    partMinDistance = elem.Key;
                }
            }

            // Fix by hand some cases
            if (gameObject.name.Contains("obj_000014") &&
                String.Compare(partMinDistance, "powerno3-top") == 0)
            {
                Vector3 cameraPositionObjectFrame = gameObject.transform
                    .InverseTransformPoint(cameraPosition);
                if (cameraPositionObjectFrame.x > 0.15 && cameraPositionObjectFrame.y < 0.25)
                    partMinDistance = "powerno3-right";
            }
            if (gameObject.name.Contains("033_spatula") &&
                (String.Compare(partMinDistance, "lateralno3-left") == 0 || 
                 String.Compare(partMinDistance, "lateralno3-right") == 0  ) )
            {
                Vector3 cameraPositionObjectFrame = gameObject.transform
                    .InverseTransformPoint(cameraPosition);
                if (cameraPositionObjectFrame.x > -0.15 && cameraPositionObjectFrame.x < 0.15) 
                    partMinDistance = "pinchno3";
            }
            
            bool flag = true;
            foreach (KeyValuePair<string, Color> elem in part2color)
            {
                if (String.Compare(elem.Key, partMinDistance) == 0)
                {
                    Debug.DrawLine(cameraPosition, objCenter, part2color[elem.Key]);

                    if (showPartsStats)
                        part2count[partMinDistance] += 1;

                    flag = false;
                    break;
                }
            }
            if (flag)
            {
                Debug.LogError("Something went wrong. Stopping execution . . .");
                // Stop execution
                UnityEditor.EditorApplication.isPlaying = false;
            }
                
        }

        if (showPartsStats)
        {
            foreach (KeyValuePair<string, int> elem in part2count)
                Debug.Log("[" + distanceMethod + "]   " + elem.Key + "   " + elem.Value);
        }
        showPartsStats = false;

    }

    // Update is called once per frame
    void Update()
    {
        if (elapsedTime > 1)
        {
            if (string.Compare(distanceMethod, "partCenter") == 0)
                partCenterComputation();
            else if (string.Compare(distanceMethod, "partCluster") == 0)
                partClusterComputation();
            else
            {
                Debug.LogError("value \"" + distanceMethod + "\" for distanceMethod field " +
                            "is not recognized. Stopping execution . . .");
                // Stop execution
                UnityEditor.EditorApplication.isPlaying = false;
            }
        }
        else{
            elapsedTime += Time.deltaTime;
        }

    }
}
