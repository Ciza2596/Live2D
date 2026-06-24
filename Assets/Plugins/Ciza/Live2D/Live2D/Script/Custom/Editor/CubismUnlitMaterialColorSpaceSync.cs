/**
 * Copyright(c) Live2D Inc. All rights reserved.
 *
 * Use of this source code is governed by the Live2D Open Software license
 * that can be found at https://www.live2d.com/eula/live2d-open-software-license-agreement_en.html.
 */


using UnityEditor;
using UnityEngine;


namespace Live2D.Cubism.Editor
{
	/// <summary>
	/// Keeps Cubism unlit materials aligned with the project's active color space.
	/// </summary>
	[InitializeOnLoad]
	public sealed class CubismUnlitMaterialColorSpaceSync : AssetPostprocessor
	{
		/// <summary>
		/// Resource directory of builtin Cubism materials.
		/// </summary>
		private const string MaterialsResourceDirectory = "Live2D/Cubism/Materials";

		/// <summary>
		/// Default Cubism unlit shader name.
		/// </summary>
		private const string UnlitShaderName = "Live2D Cubism/Unlit";

		/// <summary>
		/// Cubism unlit shader for gamma-authored textures in Linear projects.
		/// </summary>
		private const string UnlitInLinearForGammaShaderName = "Live2D Cubism/Unlit In Linear For Gamma";

		/// <summary>
		/// Last synchronized project color space.
		/// </summary>
		private static ColorSpace LastColorSpace { get; set; }

		/// <summary>
		/// Time for the next color-space check.
		/// </summary>
		private static double NextColorSpaceCheckTime { get; set; }

		/// <summary>
		/// Whether a delayed synchronization is already queued.
		/// </summary>
		private static bool IsSyncQueued { get; set; }


		/// <summary>
		/// Forces material synchronization from the Unity menu.
		/// </summary>
		[MenuItem("Live2D/Cubism/Sync Unlit Materials For Color Space")]
		public static void ForceSync()
		{
			LastColorSpace = PlayerSettings.colorSpace;
			SynchronizeMaterials();
		}


		static CubismUnlitMaterialColorSpaceSync()
		{
			LastColorSpace = PlayerSettings.colorSpace;

			EditorApplication.update += Update;
			QueueSync();
		}


		/// <summary>
		/// Called by Unity on asset import.
		/// </summary>
		/// <param name="importedAssetPaths">Paths of imported assets.</param>
		/// <param name="deletedAssetPaths">Paths of removed assets.</param>
		/// <param name="movedAssetPaths">Paths of moved assets.</param>
		/// <param name="movedFromAssetPaths">Paths of moved assets before moving.</param>
		private static void OnPostprocessAllAssets(string[] importedAssetPaths, string[] deletedAssetPaths, string[] movedAssetPaths, string[] movedFromAssetPaths)
		{
			if (ContainsRelevantAsset(importedAssetPaths) || ContainsRelevantAsset(movedAssetPaths))
			{
				QueueSync();
			}
		}


		/// <summary>
		/// Checks whether the project color space changed while the editor is open.
		/// </summary>
		private static void Update()
		{
			if (EditorApplication.timeSinceStartup < NextColorSpaceCheckTime)
			{
				return;
			}

			NextColorSpaceCheckTime = EditorApplication.timeSinceStartup + 2.0;

			var colorSpace = PlayerSettings.colorSpace;

			if (colorSpace == LastColorSpace)
			{
				return;
			}

			LastColorSpace = colorSpace;
			QueueSync();
		}


		/// <summary>
		/// Queues material synchronization after the current asset import/editor event finishes.
		/// </summary>
		private static void QueueSync()
		{
			if (IsSyncQueued)
			{
				return;
			}

			IsSyncQueued = true;
			EditorApplication.delayCall += SynchronizeMaterials;
		}


		/// <summary>
		/// Switches all builtin Cubism unlit materials to the shader matching the project color space.
		/// </summary>
		private static void SynchronizeMaterials()
		{
			IsSyncQueued = false;

			if (EditorApplication.isCompiling || EditorApplication.isUpdating)
			{
				QueueSync();
				return;
			}

			var targetShader = GetTargetShader();

			if (targetShader == null)
			{
				return;
			}

			var materials = Resources.LoadAll<Material>(MaterialsResourceDirectory);
			var hasChanges = false;

			foreach (var material in materials)
			{
				if (!IsUnlitMaterial(material))
				{
					continue;
				}

				if (material.shader == targetShader)
				{
					continue;
				}

				material.shader = targetShader;
				EditorUtility.SetDirty(material);
				hasChanges = true;
			}

			if (!hasChanges)
			{
				return;
			}

			AssetDatabase.SaveAssets();
		}


		/// <summary>
		/// Gets the target unlit shader for the current project color space.
		/// </summary>
		/// <returns>The shader to apply to Cubism unlit materials.</returns>
		private static Shader GetTargetShader()
		{
			var shaderName = PlayerSettings.colorSpace == ColorSpace.Linear ? UnlitInLinearForGammaShaderName : UnlitShaderName;
			var shader = Shader.Find(shaderName);

			if (shader == null)
			{
				Debug.LogWarning("CubismUnlitMaterialColorSpaceSync : Shader not found. " + shaderName);
			}

			return shader;
		}


		/// <summary>
		/// Checks whether any imported or moved asset should trigger material synchronization.
		/// </summary>
		/// <param name="assetPaths">Imported or moved asset paths.</param>
		/// <returns><see langword="true"/> if synchronization should run.</returns>
		private static bool ContainsRelevantAsset(string[] assetPaths)
		{
			foreach (var assetPath in assetPaths)
			{
				if (assetPath.EndsWith("/UnlitInLinearForGamma.shader") || IsCubismUnlitMaterialAsset(assetPath))
				{
					return true;
				}
			}

			return false;
		}


		/// <summary>
		/// Checks whether an asset path points to a Cubism unlit material resource.
		/// </summary>
		/// <param name="assetPath">Asset path.</param>
		/// <returns><see langword="true"/> if the asset should trigger synchronization.</returns>
		private static bool IsCubismUnlitMaterialAsset(string assetPath)
		{
			if (!assetPath.EndsWith(".mat"))
			{
				return false;
			}

			var material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);

			if (!IsUnlitMaterial(material))
			{
				return false;
			}

			foreach (var cubismMaterial in Resources.LoadAll<Material>(MaterialsResourceDirectory))
			{
				if (material == cubismMaterial)
				{
					return true;
				}
			}

			return false;
		}


		/// <summary>
		/// Checks whether a material is a Cubism unlit material.
		/// </summary>
		/// <param name="material">Material to check.</param>
		/// <returns><see langword="true"/> if the material should be synchronized.</returns>
		private static bool IsUnlitMaterial(Material material)
		{
			return material != null && material.name.StartsWith("Unlit");
		}
	}
}
