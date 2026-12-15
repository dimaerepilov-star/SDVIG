using System;
using UnityEditor;
using UnityEngine;

namespace Sdvig.Yard.Editor
{
    // Only the art in this scene needs these settings. Other imports keep their defaults.
    sealed class YardImport : AssetPostprocessor
    {
        const string Art = "Assets/Sdvig/Art/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Art, StringComparison.Ordinal)) return;
            var t = (TextureImporter)assetImporter;
            if (assetPath.EndsWith("/Sdvig.png", StringComparison.Ordinal) ||
                assetPath.EndsWith("/Foreman.png", StringComparison.Ordinal) ||
                assetPath.EndsWith("Workwear.png", StringComparison.Ordinal) ||
                assetPath.EndsWith("TruckColor.png", StringComparison.Ordinal))
            {
                t.isReadable = assetPath.EndsWith("Workwear.png", StringComparison.Ordinal);
                t.filterMode = FilterMode.Point;
                t.mipmapEnabled = false;
                t.wrapMode = TextureWrapMode.Clamp;
                t.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }
            if (assetPath.EndsWith(".hdr", StringComparison.Ordinal))
            {
                t.textureShape = TextureImporterShape.TextureCube;
                t.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
                t.maxTextureSize = 1024;
                t.mipmapEnabled = true;
                return;
            }
            if (assetPath.EndsWith("grass_bermuda_01.png", StringComparison.Ordinal))
            {
                t.alphaIsTransparency = true;
                t.mipMapsPreserveCoverage = true;
                t.alphaTestReferenceValue = .45f;
                t.textureCompression = TextureImporterCompression.CompressedHQ;
            }
            if (assetPath.EndsWith("_n.jpg", StringComparison.Ordinal))
            {
                t.textureType = TextureImporterType.NormalMap;
                t.sRGBTexture = false;
            }
            t.anisoLevel = 8;
            t.filterMode = FilterMode.Trilinear;
        }

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Art, StringComparison.Ordinal)) return;
            var m = (ModelImporter)assetImporter;
            bool actor = IsRig();
            m.importCameras = m.importLights = false;
            m.materialName = ModelImporterMaterialName.BasedOnMaterialName;
            m.materialLocation = ModelImporterMaterialLocation.InPrefab;
            m.importAnimation = actor;
            m.animationType = actor ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            m.isReadable = false;
            m.meshCompression = ModelImporterMeshCompression.Off;
            m.optimizeMeshPolygons = true;
            m.optimizeMeshVertices = true;
            if (!actor) return;
            m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            m.animationCompression = ModelImporterAnimationCompression.Off;
            m.optimizeGameObjects = false;
        }

        bool IsRig() => assetPath==Art+"Models/Worker.fbx" || assetPath==Art+"Models/Hands.fbx" ||
            assetPath==Art+"Models/Foreman.fbx" || assetPath==Art+"Models/Grip.fbx" || assetPath==Art+"Models/FieldKit.fbx" || assetPath==Art+"Resources/Outerwear.fbx" || assetPath==Art+"Models/Locomotion.fbx";

        void OnPreprocessAnimation()
        {
            if (!IsRig()) return;
            var m = (ModelImporter)assetImporter;
            var clips = m.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.name = clip.name.Substring(clip.name.LastIndexOf('|') + 1).ToLowerInvariant();
                clip.loopTime = clip.name is not ("wave" or "reach" or "jump" or "land" or "lie" or "rise" or "lower" or "stand" or "liefull" or "risefull");
                clip.keepOriginalPositionXZ = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalOrientation = true;
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
            }
            m.clipAnimations = clips;
        }
    }
}
