# Live2D Import Automation

這份文件記錄 Ciza Live2D package 匯入專案後的自動化流程，以及目前 Editor 實作的重要判斷規則。

## 目標

當 Live2D package 匯入專案時，自動完成 Live2D 基礎資源初始化、材質 shader 校正、Live2D prefab 重新匯入，以及 prefab 上必要 controller 欄位補值。

目前主要實作在：

```text
Assets/Plugins/Ciza/Live2D/Live2D/Script/Custom/Editor/Live2DImportAutomation.cs
Assets/Plugins/Ciza/Live2D/Live2D/Script/Custom/Editor/CubismUnlitMaterialColorSpaceSync.cs
```

## 1. 初始化 `Assets/Resources/Live2D`

- `Assets/Resources/Live2D` 只是預設建立位置。
- 判斷專案是否已經有 Live2D runtime resources 時，不直接檢查固定資料夾是否存在。
- 目前使用 `Resources.LoadAll<CubismMaskTexture>("Live2D/Cubism")` 尋找名為 `GlobalMaskTexture` 的資源。
- 找到資源後，會再用 `AssetDatabase.GetAssetPath()` 檢查實際路徑：
  - 必須位於任一 `Resources/Live2D/` 底下。
  - 不能位於任何 `Editor` 資料夾底下。
- 因此使用者若把真正的 Live2D resources 移到例如 `Assets/GameData/Resources/Live2D`，也會被視為已存在，不會強制重建 `Assets/Resources/Live2D`。
- 如果沒有找到 runtime resources，就會在預設位置建立：

```text
Assets/Resources/Live2D
```

- Template 來源不是硬編 package 路徑，而是透過 Unity `Resources` 取得：

```text
Resources/Live2DTemplate
```

- 實作會先嘗試 `Resources.Load<DefaultAsset>("Live2DTemplate")`。
- 若資料夾本身無法直接載入，會 fallback 到 `Resources.LoadAll<Object>("Live2DTemplate")`，用其中任一資源的 `AssetDatabase.GetAssetPath()` 反推 `Resources/Live2DTemplate` 根目錄。
- 複製時保留 template 內的資料夾結構與資源。
- 複製時使用 `AssetDatabase.CreateFolder()` 建立資料夾，並用 `AssetDatabase.CopyAsset()` 複製檔案。
- 複製時會跳過 `.DS_Store` 與所有 `.meta` 檔，讓目標 resources 產生自己的 GUID，避免和 `Resources/Live2DTemplate` 發生 GUID conflict。
- 若目標資源已存在，不會覆蓋使用者已存在的檔案。

## 1.1 觸發時機與避免重複執行

- `Live2DImportAutomation` 使用 `[InitializeOnLoad]` 與 `AssetPostprocessor`。
- Editor 啟動或 domain reload 後，會延遲檢查是否缺少 Live2D runtime resources。
- Asset import 或 move 時，如果偵測到 `Resources/Live2DTemplate` 內資源被匯入或移動，也會檢查是否需要跑完整流程。
- 不再依賴固定 package root，例如 `Assets/Plugins/Ciza/Live2D/Live2D`。
- 使用 `SessionState` 記錄排程狀態，避免同一輪 editor event 重複排程。
- 使用 `IsAutomationRunning` 避免 automation 執行中又被 asset import callback 重入。
- 如果 Unity 正在 compiling 或 updating，會延後到下一次 `EditorApplication.delayCall`。

## 2. 依專案 ColorSpace 更換 Material Shader

- 確認基本 material 與 shader 已經存在後，依照目前專案的 `PlayerSettings.colorSpace` 更新 Live2D 相關 material shader。
- 需要支援至少兩種專案色彩空間：
  - `ColorSpace.Gamma`
  - `ColorSpace.Linear`
- `Gamma` 使用：

```text
Live2D Cubism/Unlit
```

- `Linear` 使用：

```text
Live2D Cubism/Unlit In Linear For Gamma
```

- 更新目標是 `Resources.LoadAll<Material>("Live2D/Cubism/Materials")` 找到，且名稱以 `Unlit` 開頭的 Live2D material。
- 這一步會在 template 初始化後執行，避免 material 或 shader 尚未存在。
- 也會在 editor 開啟期間每隔一段時間檢查 `PlayerSettings.colorSpace` 是否改變，若改變就排程同步。

## 3. 刪除並重新匯入所有 Live2D Prefab

- 目前會用 `AssetDatabase.FindAssets("t:TextAsset")` 找出所有路徑結尾為 `.model3.json` 的資源。
- 對每個 `.model3.json`，將路徑中的 `.model3.json` 換成 `.prefab`，視為 Cubism 產生的 model prefab。
- 若該 prefab 存在，會用 `AssetDatabase.DeleteAsset()` 刪除。
- 刪除 prefab 時包在 `AssetDatabase.StartAssetEditing()` / `StopAssetEditing()` 中。
- 刪除後會對所有 `.model3.json` 執行 `AssetDatabase.ImportAsset(model3JsonPath, ImportAssetOptions.ForceUpdate)`，讓 Cubism importer 重新產生 prefab。
- 重新匯入後，會再次執行 material color-space sync。
- 這一步需要確保 prefab、material、shader 的引用最後都是有效狀態。

## 4. 自動補上 Prefab Controller 欄位

重新匯入 prefab 後，需要自動填上 prefab 上以下 component 的欄位：

- `CubismMaskController.MaskTexture`
- `CubismFadeController`

### 尋找規則

假設 prefab 或模型名稱為 `XXX`。

#### MaskTexture

1. 先在 prefab 同層資料夾尋找同名資源：`XXXMaskTexture`。
2. 如果同層沒有，往上一層資料夾尋找：`XXXMaskTexture`。
3. 如果仍然沒有同名資源，改在同層資料夾尋找任意可用的 mask texture。
4. 如果同層沒有任意可用的 mask texture，再往上一層資料夾尋找任意可用的 mask texture。

#### Fade Motion List

1. 先在 prefab 同層資料夾尋找同名資源：`XXX.fadeMotionList`。
2. 如果同層沒有，往上一層資料夾尋找：`XXX.fadeMotionList`。
3. 如果仍然沒有同名資源，改在同層資料夾尋找任意 `.fadeMotionList`。
4. 如果同層沒有任意 `.fadeMotionList`，再往上一層資料夾尋找任意 `.fadeMotionList`。

### 指派規則

- 找到 mask texture 後，填入 prefab 上的 `CubismMaskController.MaskTexture`。
- 找到 fade motion list 後，填入 prefab 上的 `CubismFadeController.CubismFadeMotionList`。
- 修復 prefab 時使用 `PrefabUtility.LoadPrefabContents()` / `SaveAsPrefabAsset()` / `UnloadPrefabContents()`。
- 指派 `CubismFadeController.CubismFadeMotionList` 後，會呼叫 `CubismFadeController.Refresh()`。
- 如果找不到資源，不應中斷整個流程；應留下清楚 log，指出 prefab 名稱、缺少的欄位與搜尋過的位置。

## 5. Editor Menu

目前 Ciza 相關工具集中在 Unity menu：

```text
Live2D/Ciza
```

包含：

- `Run Import Automation`
- `Repair Prefab Controller References`
- `Sync Unlit Materials For Color Space`

## 優先順序

1. 確認是否已存在真正的 Live2D runtime resources。
2. 若不存在，從 `Resources/Live2DTemplate` 初始化到預設 `Assets/Resources/Live2D`。
3. 依 ColorSpace 更新 Live2D material shader。
4. 刪除現有 Live2D prefab 並重新匯入。
5. 自動補上 `CubismMaskController` 與 `CubismFadeController` 欄位。

## 後續實作注意

- 實作應放在 editor-only 程式碼中，避免 runtime build 帶入 editor API。
- 需要避免重複匯入造成無限循環。
- 批次處理時應使用 `AssetDatabase.StartAssetEditing()` / `StopAssetEditing()` 或同等保護，並確保例外時能恢復狀態。
- 每個步驟都需要 log，方便確認流程跑到哪裡與哪個資源失敗。

## 原始四步重點

1. Live2D resources 初始化與 template 複製。
2. 依 ColorSpace 更新 Live2D material shader。
3. 刪除現有 Live2D prefab 並重新匯入。
4. 自動補上 `CubismMaskController` 與 `CubismFadeController` 欄位。
