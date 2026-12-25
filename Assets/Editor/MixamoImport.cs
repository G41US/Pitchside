using UnityEditor;
using UnityEngine;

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

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/People/")) return;
            var ti = (TextureImporter)assetImporter;
            if (!assetPath.EndsWith("Digits.png")) { ti.maxTextureSize = 1024; ti.wrapMode = TextureWrapMode.Clamp; return; }
            ti.isReadable = true; // stamped onto shirts at run time
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.mipmapEnabled = false;
            ti.sRGBTexture = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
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
                c.lockRootPositionXZ = false; // travel goes to root motion, which the game ignores; baked in, bodies slide off and snap back
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
            }
            mi.clipAnimations = clips;
        }
    }
}
