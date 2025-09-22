using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine.Perception.Randomization.Parameters;
using UnityEngine.Perception.Randomization.Randomizers.Tags;
using UnityEngine.Perception.Randomization.Samplers;
using UnityEngine.Scripting.APIUpdating;

namespace UnityEngine.Perception.Randomization.Randomizers
{
    /// <summary>
    /// TODO
    /// </summary>
    [Serializable]
    [AddRandomizerMenu("Perception/Object Selector Randomizer")]
    [MovedFrom("UnityEngine.Perception.Randomization.Randomizers.SampleRandomizers")]
    public class ObjectSelectorRandomizer : Randomizer
    {
        public List<GameObject> objects = new List<GameObject>();
        private int numObjects;

        private UniformSampler sampler;

        protected override void OnAwake()
        {
            sampler = new UniformSampler(0, 1);
            numObjects = objects.Count;
        }

        /// <summary>
        /// Randomizes the position of tagged objects at the start of each scenario iteration
        /// </summary>
        protected override void OnIterationStart()
        {
            float sampledVal = sampler.Sample();
            int idxSelectedObj = (int) (sampledVal * numObjects);
            if (idxSelectedObj == numObjects)
            {
                // happens when sampledVal == 1
                idxSelectedObj = numObjects - 1;
            }

            for (int i = 0; i < objects.Count; i++)
            {
                if (i != idxSelectedObj)
                {
                    // object
                    objects[i].SetActive(false);
                    // children
                    foreach (Transform childTransform in objects[i].transform)
                        childTransform.gameObject.SetActive(false);
                }
                else
                {
                    // object
                    objects[i].SetActive(true);
                    // children
                    foreach (Transform childTransform in objects[i].transform)
                        childTransform.gameObject.SetActive(true);
                }
            }
        }

        protected override void OnIterationEnd()
        {

        }

    }
}