# Live2D Architecture

> 狀態：Draft
> 套件：`com.ciza.live2d`
> 讀者：Maintainer

要改本套件時該改哪裡、改了會壞什麼。Host 的用法見 `../Usage.md`。

## 1. 套件組成

| 資料夾 | asmdef | Namespace | 依賴 |
|---|---|---|---|
| `Script/`（`Cubism/` + `Custom/`） | `Live2D.Cubism`（`autoReferenced`、`allowUnsafeCode`、所有平台） | `Live2D.Cubism.*` | 無 |
| `Script/Cubism/Editor/` | `Live2D.Cubism.Editor`（`includePlatforms: Editor`） | `Live2D.Cubism.Editor.*` | `Live2D.Cubism` |

- `Live2D.Cubism.asmdef` 放在 `Script/`，比 `Cubism/` 高一層，所以 `Custom/` 和 SDK 編進
  同一個 assembly。SDK 類別因此能實作 Custom 介面。
- 不引用任何其他 Ciza 插件，與 `../_Index.md` 的 `> 依賴：無。` 一致。
- 套件外、本 repo 內：`Assets/Plugins/Ciza/Live2D/Example/`（SDK 範例，透過 `Default/Live2D.Example.asmref`
  併入 `Live2D.Cubism`，以及 `Live2DPlayer` / `Live2DPlayer.Editor` asmdef）
  和 `Assets/_Other/`（範例模型）。兩者都不隨套件發佈，套件也從不引用它們。

## 2. 目錄分層

```text
Script/
  Live2D.Cubism.asmdef
  Cubism/        Vendored Cubism SDK for Unity 5-r.3, with Ciza edits (section 6)
    Core/ Framework/ Rendering/ Editor/ Plugins/ (native libraries)
    Rendering/Resources/Live2D/Cubism/   built-in materials, shaders, GlobalMaskTexture
    cubism-info.yml CHANGELOG.md LICENSE.md NOTICE*.md README*.md
  Custom/        Ciza code: CubismExtension + lifecycle interfaces
```

| 層 | 可以改嗎？ |
|---|---|
| `Custom/` | 可以。新的 Ciza 行為放這裡。 |
| `Cubism/` | 只做把 SDK 元件接上 `Custom/` 所需的最小改動（wrapper、介面清單、拿掉 `enabled` 檢查）。每一處改動都要列在第 6 節。 |
| `Cubism/Plugins/`、`Cubism/Rendering/Resources/` | 只在升級 SDK 時替換。 |

## 3. 組裝方式

沒有 Installer、service map 或 EventHandler。`CubismExtension`（static）每次呼叫時用
`GetComponentsInChildren<T>()` 找元件，再呼叫 Custom 介面。

兩種更新模式並存：

| 模式 | 由誰驅動 | 順序 |
|---|---|---|
| SDK 預設 | `CubismModel` 把 `OnModelUpdate` 掛到 player loop（`PreLateUpdate` 尾端）；`CubismUpdateController.LateUpdate` 依 `ExecutionOrder` 排序呼叫 `ILateUpdatable` | Unity |
| Ciza 手動 | Host 呼叫 `Initialize*`（設 `IsAttachedModelUpdate = false`），再呼叫 `Refresh` | Host |

## 4. 主要資料流

```text
InitializeWithDisableAll
  -> all child Behaviour.enabled = false
  -> RenderController.SortingMode, IsAttachedModelUpdate = false
  -> IAwakable -> IEnable (RenderController subscribes OnDynamicDrawableData) -> IResetable -> IStartable
  -> CubismModel.OnEnable (WasJustEnabled, Revive)
Refresh
  -> ForceTick: ForceUpdateNow -> OnModelUpdate -> write parameters/parts -> TaskableModel.UpdateNow
       -> CubismModel.Update -> read parameters back -> OnDynamicDrawableData -> CubismRenderer meshes
  -> LateTick: ILateUpdatable.OnLateUpdate (hierarchy order; RenderController applies opacity / multiply color)
Release
  -> CubismModel.OnDisable (detach player-loop delegate) -> IDisable (unsubscribe, destroy PlayableGraph)
```

推測：因為 `LateTick` 在 core 更新之後執行，`ILateUpdatable` controller
（physics、look、harmonic motion…）做的 parameter 改動要到下一次 `Refresh` 才會進到 core。

## 5. 擴充點

### 新增生命週期掛鉤

1. 在 `Custom/` 新增介面（namespace `Live2D.Cubism.Core`）。
2. 在 `CubismExtension` 的適當步驟呼叫它。
3. 在 SDK 元件上只透過薄的 wrapper 實作（`Start() => OnStart()`），並把該檔案記到第 6 節。

### 新增給 Host 的輔助方法

在 `CubismExtension` 加 `CubismModel` 的擴充方法。不要為此修改 SDK 檔案。

### 升級 Cubism SDK

`Custom/` 不修改 SDK 檔案，但 SDK 檔案依賴 `Custom/`（已驗證：SDK 的改動引用了
Custom 介面）。所以升級時必須重新套用 SDK 的改動。

1. 把目前的 `Script/Cubism/` 與同版本的原始 SDK 做 diff（git 歷史中第一次匯入，
   commit `c8376e8`，看起來是未修改的 5-r.3，位於 `Assets/_Project/Live2D/Cubism/`——推測），列出
   Ciza 的改動。第 6 節是預期的清單。
2. 用新 SDK 取代 `Script/Cubism/`；路徑不變的檔案保留原本的 `.meta`，讓資產 GUID 不變。
3. 刪除新 SDK 的 `Framework/ICubismUpdatable.cs`；把用到它的地方改名為 `ILateUpdatable`（保留在 `Custom/`）。
4. 逐一重新套用第 6 節的改動；查看新 SDK 的 `CHANGELOG.md` 是否有改名或搬移的成員。
5. `Live2D.Cubism.asmdef` 留在 `Script/`（`Cubism/` 之上）；新 SDK 若在 `Cubism/` 內放了 asmdef 就刪掉
   （推測：第二個 asmdef 會把 `Custom/` 與 SDK 拆開）。
6. 更新 `cubism-info.yml` / `package.json` 的 `description`，在 `Changelog.md` 加一條，並執行第 7 節。

## 6. 改動規則

### Ciza 修改過的 SDK 檔案（已與 commit `c8376e8` diff 驗證）

| 檔案（在 `Script/Cubism/` 下） | 改動 |
|---|---|
| `Core/CubismModel.cs` | `IsAttachedModelUpdate`；`Update`、`OnEnable`、`OnDisable` 改為 public |
| `Framework/CubismUpdateController.cs`、`CubismUpdateExecutionOrder.cs`、`CubismParameterStore.cs` | `ICubismUpdatable` -> `ILateUpdatable` |
| `Framework/CubismEyeBlinkController.cs`、`LookAt/CubismLookController.cs`、`MouthMovement/CubismMouthController.cs` | `IStartable` wrapper；Look 與 Mouth 拿掉 `!enabled` 檢查 |
| `Framework/HarmonicMotion/CubismHarmonicMotionController.cs` | `IStartable`、`IResetable`；拿掉 `!enabled` |
| `Framework/Physics/CubismPhysicsController.cs` | `IAwakable`、`IStartable` |
| `Framework/MotionFade/CubismFadeController.cs` | `IEnable`；拿掉 `!enabled`；`playingMotions` 加 null 防護 |
| `Framework/Expression/CubismExpressionController.cs`、`Pose/CubismPoseController.cs` | `IEnable`；拿掉 `!enabled` |
| `Framework/Motion/CubismMotionController.cs` | `IEnable`、`IDisable`、`IUpdatable`（public `Enable` / `Disable` / `OnUpdate`） |
| `Rendering/CubismRenderController.cs` | `IEnable`、`IDisable`；每次 `OnLateUpdate` 套用 multiply color；screen color 與 blend-color handler 被註解掉；profiler sample |
| `Rendering/CubismRenderer.cs` | `Material` 使用 `sharedMaterial`；`OnDrawableVisiblityDidChange` 改名為 `OnDrawableVisibilityDidChange` |
| `Rendering/ICubismBlendColorHandler.cs` | 移除未使用的 `using` |
| `Rendering/Masking/CubismMaskController.cs` | `IStartable`、`IDestroyable`；拿掉 `!enabled` |
| `Rendering/Resources/.../Materials/Unlit.mat` | 被較新的 Unity 重新序列化（無刻意改動，推測） |

這些檔案很多也被重新排版過（tab、合併行）；diff 時忽略空白。

### Breaking change（對 Host；記在 `../Changelog.md`）

- `CubismExtension` 或 Custom 介面的簽名改變（Host 會實作這些介面）。
- 把 `ILateUpdatable` 移出 `Live2D.Cubism.Framework`，或改任何 Custom 介面的 namespace。
- 恢復 `!enabled` 檢查或 `material`（instance）行為：會改變使用 `InitializeWithDisableAll` 的 Host 的執行結果。
- 改變 `.meta` GUID，尤其是 `Script/Live2D.Cubism.asmdef.meta`（`b2b60b59554a33b41b16ef821fecbac2`），其他 asmdef 以 GUID 引用它。
- 改變 `CreateAssetMenu` / `MenuItem` 路徑。

### 已知的 Host

| Host | 接觸本套件的檔案 |
|---|---|
| `Example/Live2DPlayer`（本 repo） | `Script/Runtime/Live2DPlayer.cs`、`Live2DParameterPlayer.cs`、`MonoAnimator.cs` |

## 7. 驗證

- 開啟 `Assets/Plugins/Ciza/Live2D/Example/Live2DPlayer/Scene/Live2DExample.unity`；進入 Play Mode，在 Inspector 改
  `Live2DPlayer` 的 state / normalized time / 鎖定的 parameter；模型應跟著變化。
- 開啟 `Assets/Plugins/Ciza/Live2D/Example/Default/` 下的場景，確認 SDK 預設更新模式仍正常。
- 把 `Assets/_Other/` 的模型拖進場景，確認匯入與 masking。
- 沒有 Test asmdef。本 repo 的專案使用 Unity 6000.3（`ProjectSettings/ProjectVersion.txt`）；
  `package.json` 宣告的最低版本是 2022.2。
- 編譯：`unity command script recompile`，再用 `unity command script recompile_status` 確認結果為 `completed` 或 `up_to_date`（Unity CLI 與 `com.unity.pipeline` 1.0.1 於 2026-12-11 確認）。
