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
    /// Randomizes the position of objects tagged with a PositionRandomizerTag
    /// </summary>
    [Serializable]
    [AddRandomizerMenu("Perception/Position Randomizer")]
    [MovedFrom("UnityEngine.Perception.Randomization.Randomizers.SampleRandomizers")]
    public class PositionRandomizer : Randomizer
    {
        private List<Vector3> originalPosition = new List<Vector3>();

        /// <summary>
        /// The range of random positions to assign to target objects
        /// </summary>
        [Tooltip("The range of random positions to assign to target objects.")]
        public Vector3Parameter position = new Vector3Parameter
        {
            x = new UniformSampler(0, 360),
            y = new UniformSampler(0, 360),
            z = new UniformSampler(0, 360)
        };

        /// <summary>
        /// Randomizes the position of tagged objects at the start of each scenario iteration
        /// </summary>
        protected override void OnIterationStart()
        {
            var tags = tagManager.Query<PositionRandomizerTag>();
            foreach (var tag in tags)
            {
                originalPosition.Add(tag.transform.position);
                tag.transform.Translate(position.Sample());
            }
        }

        protected override void OnIterationEnd()
        {
            // Bring objects back to original position
            var tags = tagManager.Query<PositionRandomizerTag>();
            int i = 0;
            foreach (var tag in tags)
            {
                tag.transform.position = originalPosition[i];
                i++;
            }
            originalPosition.Clear();
        }

    }
}