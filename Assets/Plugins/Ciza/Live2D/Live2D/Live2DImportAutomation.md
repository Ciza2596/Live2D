# Live2D Import Automation 起點

這份文件記錄 Live2D package 匯入專案後最重要的自動化流程。後續實作先以這四步為核心，其他優化都排在這四步之後。

## 目標

當 `Assets/Plugins/Ciza/Live2D/Live2D` 這個 package 匯入專案時，自動完成 Live2D 基礎資源初始化、材質 shader 校正、Live2D prefab 重新匯入，以及 prefab 上必要 controller 欄位補值。

## 1. 初始化 `Assets/Resources/Live2D`

- Package 匯入專案時，檢查 `Assets/Resources` 底下是否存在 `Live2D` 資料夾。
- 如果 `Assets/Resources/Live2D` 不存在，就建立該資料夾。
- 建立後，將以下 template 內容複製到 `Assets/Resources/Live2D`：

```text
Assets/Plugins/Ciza/Live2D/Live2D/Script/Custom/Editor/Resources/Live2DTemplate
```

- 複製時需保留 template 內的資料夾結構與資源。
- 若目標資料夾已存在，不應覆蓋使用者已存在的資源，除非後續另有明確規則。

## 2. 依專案 ColorSpace 更換 Material Shader

- 確認基本 material 與 shader 已經存在後，依照目前專案的 `PlayerSettings.colorSpace` 更新 Live2D 相關 material 的 shader。
- 需要支援至少兩種專案色彩空間：
  - `ColorSpace.Gamma`
  - `ColorSpace.Linear`
- 更新目標是 Live2D 使用的基礎 material，而不是任意專案 material。
- 這一步應在 template 初始化之後執行，避免 material 或 shader 尚未存在。

## 3. 刪除並重新匯入所有 Live2D Prefab

- 將目前專案中所有 Live2D prefab 刪除。
- 刪除後重新匯入 Live2D 模型，重新產生 prefab。
- 重新匯入後，更新這些 prefab 的 material，讓它們使用第 2 步已依 ColorSpace 校正過的 shader/material。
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
- 找到 fade motion list 後，填入 prefab 上的 `CubismFadeController` 對應欄位。
- 如果找不到資源，不應中斷整個流程；應留下清楚 log，指出 prefab 名稱、缺少的欄位與搜尋過的位置。

## 優先順序

1. `Assets/Resources/Live2D` 初始化與 template 複製。
2. 依 ColorSpace 更新 Live2D material shader。
3. 刪除現有 Live2D prefab 並重新匯入。
4. 自動補上 `CubismMaskController` 與 `CubismFadeController` 欄位。

## 後續實作注意

- 實作應放在 editor-only 程式碼中，避免 runtime build 帶入 editor API。
- 需要避免重複匯入造成無限循環。
- 批次處理時應使用 `AssetDatabase.StartAssetEditing()` / `StopAssetEditing()` 或同等保護，並確保例外時能恢復狀態。
- 每個步驟都需要 log，方便確認流程跑到哪裡與哪個資源失敗。
