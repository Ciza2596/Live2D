/**
 * Copyright(c) Live2D Inc. All rights reserved.
 *
 * Use of this source code is governed by the Live2D Open Software license
 * that can be found at https://www.live2d.com/eula/live2d-open-software-license-agreement_en.html.
 */


using Live2D.Cubism.Framework.MotionFade;
using Live2D.Cubism.Rendering.Masking;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;


namespace Live2D.Cubism.Editor
{
	/// <summary>
	/// Runs Ciza Live2D project import setup and prefab reference repair.
	/// </summary>
	[InitializeOnLoad]
	public sealed class Live2DImportAutomation : AssetPostprocessor
	{
		private const string TemplateResourcePath = "Live2DTemplate";
		private const string Live2DResourcePath = "Live2D";
		private const string Live2DCubismResourcePath = Live2DResourcePath + "/Cubism";
		private const string GlobalMaskTextureName = "GlobalMaskTexture";
		private const string ResourcesDirectory = "Assets/Resources";
		private const string Live2DResourcesDirectory = ResourcesDirectory + "/Live2D";
		private const string FullAutomationQueuedSessionKey = "Ciza.Live2D.ImportAutomation.FullAutomationQueued";
		private const string RepairQueuedSessionKey = "Ciza.Live2D.ImportAutomation.RepairQueued";

		private static bool IsAutomationRunning { get; set; }


		static Live2DImportAutomation()
		{
			EditorApplication.delayCall += RunStartupAutomation;
		}


		/// <summary>
		/// Runs the complete import automation manually.
		/// </summary>
		[MenuItem("Live2D/Ciza/Run Import Automation")]
		public static void RunFullAutomationFromMenu()
		{
			QueueFullAutomation("manual");
		}


		/// <summary>
		/// Repairs all generated Live2D prefab controller references manually.
		/// </summary>
		[MenuItem("Live2D/Ciza/Repair Prefab Controller References")]
		public static void RepairPrefabReferencesFromMenu()
		{
			QueuePrefabReferenceRepair();
		}


		private static void OnPostprocessAllAssets(
			string[] importedAssetPaths,
			string[] deletedAssetPaths,
			string[] movedAssetPaths,
			string[] movedFromAssetPaths)
		{
			if (IsAutomationRunning)
			{
				return;
			}

			var changedAssetPaths = importedAssetPaths.Concat(movedAssetPaths).ToArray();

			if (ShouldRunFullAutomationFor(changedAssetPaths))
			{
				QueueFullAutomation("package import");
				return;
			}

			if (ContainsModel3Json(changedAssetPaths) || ContainsGeneratedModelPrefab(changedAssetPaths))
			{
				QueuePrefabReferenceRepair();
			}
		}


		private static void RunStartupAutomation()
		{
			if (IsAutomationRunning)
			{
				return;
			}

			if (EditorApplication.isCompiling || EditorApplication.isUpdating)
			{
				EditorApplication.delayCall += RunStartupAutomation;
				return;
			}

			if (!HasLive2DRuntimeResources())
			{
				QueueFullAutomation("missing Live2D runtime Resources");
				return;
			}

			EnsureTemplateResources();
			CubismUnlitMaterialColorSpaceSync.ForceSync();
		}


		private static void QueueFullAutomation(string reason)
		{
			if (SessionState.GetBool(FullAutomationQueuedSessionKey, false))
			{
				return;
			}

			SessionState.SetBool(FullAutomationQueuedSessionKey, true);
			EditorApplication.delayCall += () => RunFullAutomation(reason);
		}


		private static void QueuePrefabReferenceRepair()
		{
			if (SessionState.GetBool(RepairQueuedSessionKey, false))
			{
				return;
			}

			SessionState.SetBool(RepairQueuedSessionKey, true);
			EditorApplication.delayCall += RepairAllGeneratedPrefabReferences;
		}


		private static void RunFullAutomation(string reason)
		{
			SessionState.SetBool(FullAutomationQueuedSessionKey, false);

			if (IsAutomationRunning)
			{
				QueueFullAutomation(reason);
				return;
			}

			if (EditorApplication.isCompiling || EditorApplication.isUpdating)
			{
				QueueFullAutomation(reason);
				return;
			}

			IsAutomationRunning = true;

			try
			{
				Debug.Log("Live2DImportAutomation : Running import automation. Reason: " + reason);

				EnsureTemplateResources();
				CubismUnlitMaterialColorSpaceSync.ForceSync();

				var model3JsonPaths = FindAllModel3JsonPaths();

				DeleteGeneratedModelPrefabs(model3JsonPaths);
				ReimportModels(model3JsonPaths);

				CubismUnlitMaterialColorSpaceSync.ForceSync();
				RepairGeneratedPrefabReferences(model3JsonPaths);

				AssetDatabase.SaveAssets();
				Debug.Log("Live2DImportAutomation : Import automation finished. Models: " + model3JsonPaths.Length);
			}
			finally
			{
				IsAutomationRunning = false;
			}
		}


		private static bool EnsureTemplateResources()
		{
			if (HasLive2DRuntimeResources())
			{
				return false;
			}

			var templateDirectory = GetTemplateDirectory();

			if (string.IsNullOrEmpty(templateDirectory))
			{
				Debug.LogWarning("Live2DImportAutomation : Template resource not found. Resources/" + TemplateResourcePath);
				return false;
			}

			if (!AssetDatabase.IsValidFolder(ResourcesDirectory))
			{
				AssetDatabase.CreateFolder("Assets", "Resources");
			}

			if (!AssetDatabase.IsValidFolder(Live2DResourcesDirectory))
			{
				AssetDatabase.CreateFolder(ResourcesDirectory, "Live2D");
			}

			CopyTemplateContents(templateDirectory, Live2DResourcesDirectory);

			AssetDatabase.Refresh();
			Debug.Log("Live2DImportAutomation : Created " + Live2DResourcesDirectory + " from template.");
			return true;
		}


		private static bool HasLive2DRuntimeResources()
		{
			return Resources.LoadAll<CubismMaskTexture>(Live2DCubismResourcePath)
				.Any(asset => asset.name == GlobalMaskTextureName && IsRuntimeResourceAsset(asset));
		}


		private static bool IsRuntimeResourceAsset(UnityEngine.Object asset)
		{
			var assetPath = AssetDatabase.GetAssetPath(asset);

			return IsRuntimeResourceAssetPath(assetPath);
		}


		private static bool IsRuntimeResourceAssetPath(string assetPath)
		{
			return !string.IsNullOrEmpty(assetPath)
				&& assetPath.Contains("/Resources/" + Live2DResourcePath + "/")
				&& !ContainsEditorFolder(assetPath);
		}


		private static bool ContainsEditorFolder(string assetPath)
		{
			return ("/" + assetPath.Replace("\\", "/") + "/").Contains("/Editor/");
		}


		private static string GetTemplateDirectory()
		{
			var templateFolder = Resources.Load<DefaultAsset>(TemplateResourcePath);

			if (templateFolder != null)
			{
				return AssetDatabase.GetAssetPath(templateFolder);
			}

			var templateAssets = Resources.LoadAll<UnityEngine.Object>(TemplateResourcePath);
			var templateAssetPath = templateAssets
				.Select(AssetDatabase.GetAssetPath)
				.FirstOrDefault(assetPath => !string.IsNullOrEmpty(assetPath));

			return string.IsNullOrEmpty(templateAssetPath)
				? null
				: GetTemplateDirectoryFromResourceAssetPath(templateAssetPath);
		}


		private static string GetTemplateDirectoryFromResourceAssetPath(string assetPath)
		{
			var marker = "/Resources/" + TemplateResourcePath;
			var markerIndex = assetPath.IndexOf(marker, StringComparison.Ordinal);

			if (markerIndex < 0)
			{
				return null;
			}

			return assetPath.Substring(0, markerIndex + marker.Length);
		}


		private static void CopyTemplateContents(string sourceRoot, string targetRoot)
		{
			foreach (var sourceAbsolutePath in Directory.GetFileSystemEntries(ToAbsolutePath(sourceRoot)))
			{
				var sourcePath = ToAssetPath(sourceAbsolutePath);

				if (ShouldSkipTemplateFile(sourcePath))
				{
					continue;
				}

				var targetPath = targetRoot + "/" + Path.GetFileName(sourcePath);

				if (Directory.Exists(sourceAbsolutePath))
				{
					if (!AssetDatabase.IsValidFolder(targetPath))
					{
						AssetDatabase.CreateFolder(targetRoot, Path.GetFileName(sourcePath));
					}

					CopyTemplateContents(sourcePath, targetPath);
					continue;
				}

				if (File.Exists(ToAbsolutePath(targetPath)))
				{
					continue;
				}

				if (!AssetDatabase.CopyAsset(sourcePath, targetPath))
				{
					Debug.LogWarning("Live2DImportAutomation : Failed to copy template asset. " + sourcePath + " -> " + targetPath);
				}
			}
		}


		private static bool ShouldSkipTemplateFile(string path)
		{
			var fileName = Path.GetFileName(path);
			return fileName == ".DS_Store" || fileName.EndsWith(".meta");
		}


		private static void DeleteGeneratedModelPrefabs(IEnumerable<string> model3JsonPaths)
		{
			var prefabPaths = model3JsonPaths
				.Select(GetPrefabPathFromModel3JsonPath)
				.Where(File.Exists)
				.ToArray();

			if (prefabPaths.Length == 0)
			{
				return;
			}

			AssetDatabase.StartAssetEditing();

			try
			{
				foreach (var prefabPath in prefabPaths)
				{
					if (!AssetDatabase.DeleteAsset(prefabPath))
					{
						Debug.LogWarning("Live2DImportAutomation : Failed to delete generated prefab. " + prefabPath);
					}
				}
			}
			finally
			{
				AssetDatabase.StopAssetEditing();
			}
		}


		private static void ReimportModels(IEnumerable<string> model3JsonPaths)
		{
			foreach (var model3JsonPath in model3JsonPaths)
			{
				AssetDatabase.ImportAsset(model3JsonPath, ImportAssetOptions.ForceUpdate);
			}
		}


		private static void RepairAllGeneratedPrefabReferences()
		{
			SessionState.SetBool(RepairQueuedSessionKey, false);

			if (IsAutomationRunning)
			{
				QueuePrefabReferenceRepair();
				return;
			}

			if (EditorApplication.isCompiling || EditorApplication.isUpdating)
			{
				QueuePrefabReferenceRepair();
				return;
			}

			IsAutomationRunning = true;

			try
			{
				RepairGeneratedPrefabReferences(FindAllModel3JsonPaths());
				AssetDatabase.SaveAssets();
			}
			finally
			{
				IsAutomationRunning = false;
			}
		}


		private static void RepairGeneratedPrefabReferences(IEnumerable<string> model3JsonPaths)
		{
			foreach (var model3JsonPath in model3JsonPaths)
			{
				var prefabPath = GetPrefabPathFromModel3JsonPath(model3JsonPath);

				if (!File.Exists(prefabPath))
				{
					Debug.LogWarning("Live2DImportAutomation : Generated prefab not found for model. " + model3JsonPath);
					continue;
				}

				RepairPrefabReferences(prefabPath);
			}
		}


		private static void RepairPrefabReferences(string prefabPath)
		{
			var prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
			var hasChanges = false;

			try
			{
				var modelName = prefabRoot.name;
				var prefabFolder = GetAssetFolder(prefabPath);
				var searchedMaskLocations = new List<string>();
				var searchedFadeLocations = new List<string>();
				var maskTexture = FindMaskTexture(modelName, prefabFolder, searchedMaskLocations);
				var fadeMotionList = FindFadeMotionList(modelName, prefabFolder, searchedFadeLocations);

				foreach (var maskController in prefabRoot.GetComponentsInChildren<CubismMaskController>(true))
				{
					if (maskTexture == null)
					{
						Debug.LogWarning("Live2DImportAutomation : MaskTexture not found for prefab " + prefabPath + ". Searched: " + string.Join(", ", searchedMaskLocations.ToArray()));
						continue;
					}

					maskController.MaskTexture = maskTexture;
					EditorUtility.SetDirty(maskController);
					hasChanges = true;
				}

				foreach (var fadeController in prefabRoot.GetComponentsInChildren<CubismFadeController>(true))
				{
					if (fadeMotionList == null)
					{
						Debug.LogWarning("Live2DImportAutomation : .fadeMotionList not found for prefab " + prefabPath + ". Searched: " + string.Join(", ", searchedFadeLocations.ToArray()));
						continue;
					}

					fadeController.CubismFadeMotionList = fadeMotionList;
					fadeController.Refresh();
					EditorUtility.SetDirty(fadeController);
					hasChanges = true;
				}

				if (!hasChanges)
				{
					return;
				}

				PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
				Debug.Log("Live2DImportAutomation : Repaired prefab controller references. " + prefabPath);
			}
			finally
			{
				PrefabUtility.UnloadPrefabContents(prefabRoot);
			}
		}


		private static CubismMaskTexture FindMaskTexture(string modelName, string prefabFolder, ICollection<string> searchedLocations)
		{
			var parentFolder = GetParentAssetFolder(prefabFolder);
			var expectedName = modelName + "MaskTexture";

			return FindMaskTextureInFolder(prefabFolder, expectedName, searchedLocations, true)
				?? FindMaskTextureInFolder(parentFolder, expectedName, searchedLocations, true)
				?? FindMaskTextureInFolder(prefabFolder, expectedName, searchedLocations, false)
				?? FindMaskTextureInFolder(parentFolder, expectedName, searchedLocations, false);
		}


		private static CubismFadeMotionList FindFadeMotionList(string modelName, string prefabFolder, ICollection<string> searchedLocations)
		{
			var parentFolder = GetParentAssetFolder(prefabFolder);
			var expectedName = modelName + ".fadeMotionList";

			return FindFadeMotionListInFolder(prefabFolder, expectedName, searchedLocations, true)
				?? FindFadeMotionListInFolder(parentFolder, expectedName, searchedLocations, true)
				?? FindFadeMotionListInFolder(prefabFolder, expectedName, searchedLocations, false)
				?? FindFadeMotionListInFolder(parentFolder, expectedName, searchedLocations, false);
		}


		private static CubismMaskTexture FindMaskTextureInFolder(string folder, string expectedName, ICollection<string> searchedLocations, bool exactNameOnly)
		{
			foreach (var assetPath in GetAssetPathsInFolder(folder, searchedLocations))
			{
				var maskTexture = AssetDatabase.LoadAssetAtPath<CubismMaskTexture>(assetPath);

				if (maskTexture == null)
				{
					continue;
				}

				if (exactNameOnly && maskTexture.name != expectedName && Path.GetFileNameWithoutExtension(assetPath) != expectedName)
				{
					continue;
				}

				return maskTexture;
			}

			return null;
		}


		private static CubismFadeMotionList FindFadeMotionListInFolder(string folder, string expectedName, ICollection<string> searchedLocations, bool exactNameOnly)
		{
			foreach (var assetPath in GetAssetPathsInFolder(folder, searchedLocations))
			{
				var fadeMotionList = AssetDatabase.LoadAssetAtPath<CubismFadeMotionList>(assetPath);

				if (fadeMotionList == null)
				{
					continue;
				}

				var assetName = Path.GetFileNameWithoutExtension(assetPath);

				if (exactNameOnly && fadeMotionList.name != expectedName && assetName != expectedName)
				{
					continue;
				}

				return fadeMotionList;
			}

			return null;
		}


		private static IEnumerable<string> GetAssetPathsInFolder(string folder, ICollection<string> searchedLocations)
		{
			if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder))
			{
				return new string[0];
			}

			searchedLocations.Add(folder);

			var absoluteFolder = Path.Combine(Directory.GetCurrentDirectory(), folder);

			if (!Directory.Exists(absoluteFolder))
			{
				return new string[0];
			}

			return Directory.GetFiles(absoluteFolder, "*.asset", SearchOption.TopDirectoryOnly)
				.Select(ToAssetPath)
				.OrderBy(assetPath => assetPath)
				.ToArray();
		}


		private static string[] FindAllModel3JsonPaths()
		{
			return AssetDatabase.FindAssets("t:TextAsset")
				.Select(AssetDatabase.GUIDToAssetPath)
				.Where(assetPath => assetPath.EndsWith(".model3.json"))
				.OrderBy(assetPath => assetPath)
				.ToArray();
		}


		private static bool ShouldRunFullAutomationFor(IEnumerable<string> assetPaths)
		{
			if (HasLive2DRuntimeResources())
			{
				return false;
			}

			return assetPaths.Any(IsTemplateResourceAssetPath);
		}


		private static bool IsTemplateResourceAssetPath(string assetPath)
		{
			return assetPath.Contains("/Resources/" + TemplateResourcePath + "/")
				|| assetPath.EndsWith("/Resources/" + TemplateResourcePath);
		}


		private static bool ContainsModel3Json(IEnumerable<string> assetPaths)
		{
			return assetPaths.Any(assetPath => assetPath.EndsWith(".model3.json"));
		}


		private static bool ContainsGeneratedModelPrefab(IEnumerable<string> assetPaths)
		{
			return assetPaths
				.Where(assetPath => assetPath.EndsWith(".prefab"))
				.Any(assetPath => File.Exists(GetModel3JsonPathFromPrefabPath(assetPath)));
		}


		private static string GetPrefabPathFromModel3JsonPath(string model3JsonPath)
		{
			return model3JsonPath.Replace(".model3.json", ".prefab");
		}


		private static string GetModel3JsonPathFromPrefabPath(string prefabPath)
		{
			return prefabPath.Replace(".prefab", ".model3.json");
		}


		private static string GetAssetFolder(string assetPath)
		{
			return Path.GetDirectoryName(assetPath).Replace("\\", "/");
		}


		private static string GetParentAssetFolder(string assetFolder)
		{
			if (string.IsNullOrEmpty(assetFolder) || assetFolder == "Assets")
			{
				return null;
			}

			return Path.GetDirectoryName(assetFolder).Replace("\\", "/");
		}


		private static string ToAssetPath(string absolutePath)
		{
			var projectRoot = Directory.GetCurrentDirectory().Replace("\\", "/") + "/";
			return absolutePath.Replace("\\", "/").Replace(projectRoot, "");
		}


		private static string ToAbsolutePath(string assetPath)
		{
			return Path.Combine(Directory.GetCurrentDirectory(), assetPath);
		}
	}
}
