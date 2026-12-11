# Live2D

> 狀態：Draft
> 套件：`com.ciza.live2d`
> Namespace：`Live2D.Cubism.Core`、`Live2D.Cubism.Framework`、`Live2D.Cubism.Rendering`（以及其他 `Live2D.Cubism.*` SDK namespace）
> Repo：`Ciza2596/Live2D`
> 類型：執行期
> 依賴：無。

## 文件

| 文件 | 用途 | 狀態 |
|---|---|---|
| `Usage.md` | 用 `CubismExtension` 驅動 Cubism 模型；生命週期介面；必守規則 | Draft |
| `Feature/Architecture.md` | 內嵌 SDK 與 Custom 的分界、SDK 升級步驟、改動規則 | Draft |
| `Changelog.md` | 版本變更 | Ongoing |

## 插件用途

Live2D Cubism SDK for Unity 5-r.3，經過修改，讓 Host 能手動驅動模型
（`InitializeWithDisableAll` / `Refresh` / `Release`），而不是交給 Unity 的更新迴圈。

## 何時開 Usage.md

- 任務提到 Live2D、Cubism、`.model3.json` / `.moc3` 模型，或 Live2D prefab
- 程式呼叫 `InitializeWithDisableAll`、`Refresh`、`SetParameter`、`Release`、`ForceTick`、`LateTick`
- 模型初始化後不動、不眨眼或不渲染
- 編譯錯誤出現 `Live2D.Cubism`、`ICubismUpdatable`、`ILateUpdatable`

## 何時開 Feature/Architecture.md

- 要修改 `Script/Cubism/` 或 `Script/Custom/` 下的程式
- 要升級 Cubism SDK 版本
- 要修套件內的 Live2D 渲染或更新 Bug

## 觸發關鍵字

Live2D、Cubism、moc3、model3.json、parameter、sorting mode、motion、expression、physics、eye blink、mask

## 命名空間關鍵字

`Live2D.Cubism.Core`、`Live2D.Cubism.Framework`、`Live2D.Cubism.Rendering`、`Live2D.Cubism.Rendering.Masking`

## Installer 關鍵字

無。

## Manager / Handler 關鍵字

`CubismModel`、`CubismExtension`、`CubismRenderController`、`CubismUpdateController`、`IAwakable`、`IEnable`、`IResetable`、`IStartable`、`IDisable`、`IUpdatable`、`ILateUpdatable`、`IDestroyable`

## 外部服務關鍵字

無。

## 常見錯誤 / 症狀關鍵字

找不到 `ICubismUpdatable`；`InitializeWithDisableAll` 後模型不動；眨眼無效；screen color 不更新；`CubismExtension.Initialize` 出現 `NullReferenceException`；prefab 縮放不等比

## 不屬於這裡

- Spine 或其他 2D 骨架動畫
- 與 Cubism 模型無關的一般 Unity Animator / Timeline 工作
- 在 Cubism Editor 製作模型
