using UnityEditor;

namespace Pitchside.EditorTools
{
    // Imports everything in Assets/Mixamo as Humanoid so animations retarget onto the player model.
    public class MixamoImport : AssetPostprocessor
    {
        static readonly string[] Loops = { "idle", "jog", "run", "sprint", "gk_idle" };

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Mixamo/")) return;
            var mi = (ModelImporter)assetImporter;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = !assetPath.EndsWith("/player.fbx");
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        }

        void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith("Assets/Mixamo/")) return;
            var mi = (ModelImporter)assetImporter;
            var name = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool loop = System.Array.IndexOf(Loops, name) >= 0;
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.name = name;
                c.loopTime = loop;
                c.loopPose = loop;
                // Keep the body where the game puts it; movement comes from code.
                c.lockRootRotation = true;
                c.lockRootHeightY = true;
                c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
            }
            mi.clipAnimations = clips;
        }
    }
}
