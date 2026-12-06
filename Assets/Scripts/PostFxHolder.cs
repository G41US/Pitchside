using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace Pitchside
{
    // Lets runtime code reach the post-processing shaders (saved into Resources by the build script).
    public class PostFxHolder : ScriptableObject
    {
        public PostProcessResources resources;
    }
}
