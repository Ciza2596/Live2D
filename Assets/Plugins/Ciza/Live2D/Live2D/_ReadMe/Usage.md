# Live2D Usage

> 狀態：Draft
> 套件：`com.ciza.live2d`

Host 專案如何透過本套件播放 Live2D Cubism 模型。Cubism SDK 本身的功能
（importer、motion、expression、physics、masking、raycasting）請看官方
「Cubism SDK for Unity」手冊，以及 `Script/Cubism/` 裡 SDK 的 `README.md` / `CHANGELOG.md`。

## 目錄

1. [概觀](#1-概觀)
2. [必守規則](#2-必守規則)
3. [Installer](#3-installer)
4. [生命週期](#4-生命週期)
5. [主要 API](#5-主要-api)
6. [存讀檔](#6-存讀檔)
7. [製作資料](#7-製作資料)
8. [慣例](#8-慣例)
9. [不要直接呼叫](#9-不要直接呼叫)
10. [已知限制](#10-已知限制)

---

## 1. 概觀

本套件內嵌 Live2D Cubism SDK for Unity **5-r.3**（`Script/Cubism/cubism-info.yml`），並加上一層
小的程式，讓 Host 手動驅動模型，而不是交給 Unity 的 `Update` / `LateUpdate`。

| 部分 | 路徑 | 說明 |
|---|---|---|
| Cubism SDK（已修改） | `Script/Cubism/` | Core、Framework、Rendering、原生 plugin、Editor importer |
| Custom 層 | `Script/Custom/` | `CubismExtension` + 生命週期介面 |
| 內建材質 / shader | `Script/Cubism/Rendering/Resources/Live2D/Cubism/` | SDK 透過 `Resources.Load` 載入 |

所有執行期程式（SDK + Custom）都編進同一個 asmdef：`Live2D.Cubism`（auto-referenced）。
Editor 程式是 `Live2D.Cubism.Editor`。

---

## 2. 必守規則

- 縮放 Live2D prefab 時，x、y、z 要一起縮放。
- 在任何 `Refresh` / `ForceTick` / `LateTick` 之前，先呼叫一次 `InitializeWithDisableAll`（或 `Initialize`）。
  它會關掉模型在 player loop 上的自動更新（`CubismModel.IsAttachedModelUpdate = false`）。
- 模型的子物件中必須有 `CubismRenderController`；`Initialize` 讀取它時沒有做 null 檢查。
- `InitializeWithDisableAll` 之後，模型上的東西都不會自己更新。模型需要變化的每一幀，Host 都必須呼叫
  `Refresh()`（或 `ForceTick()` + `LateTick()`）。
- 模型不再被驅動時（例如在 `OnDisable`）呼叫 `Release()`。
- Parameter id 是模型裡製作的 Cubism parameter id（例如 `ParamAngleX`），區分大小寫。
- 最佳化參考：
  - <https://read01.com/2K2dBGE.amp>
  - <https://zhuanlan.zhihu.com/p/511532723>

---

## 3. Installer

本套件沒有 Installer 類別、ConfigGroup，也沒有 Host 要實作的介面。
模型是 Cubism importer 產生的 prefab；Host 透過 `CubismExtension` 初始化它（第 5 節）。
除非照官方 SDK 流程，否則不要從程式 new 出 `CubismModel`。

---

## 4. 生命週期

```text
OnEnable (host)  -> model.InitializeWithDisableAll(sortingMode)
                      disable every Behaviour under the model (Animator and CubismModel included)
                      set RenderController.SortingMode, IsAttachedModelUpdate = false
                      IAwakable.OnAwake -> IEnable.Enable -> IResetable.OnReset -> IStartable.OnStart
                      CubismModel.OnEnable()
Every frame      -> host writes parameters (Animator.Play + Animator.Update(0), SetParameter, ...)
                 -> model.Refresh()
                      ForceTick: CubismModel.ForceUpdateNow() (synchronous core update -> meshes)
                      LateTick:  ILateUpdatable.OnLateUpdate() on every child component
OnDisable (host) -> model.Release()
                      CubismModel.OnDisable() -> IDisable.Disable
```

- 每幀的呼叫由 Host 負責。除了這些擴充方法，沒有其他 Tick 入口。
- 在 `Initialize` 之前呼叫 `Refresh` 沒有防護（推測：模型仍掛著自己的
  player loop 更新，所以會被更新兩次）。

參考實作：本 repo 的 `Assets/Plugins/Ciza/Live2D/Example/Live2DPlayer/Script/Runtime/Live2DPlayer.cs`
（不隨套件發佈）。

---

## 5. 主要 API

### 驅動模型（`Live2D.Cubism.Core.CubismExtension`，Host 可安全呼叫）

```csharp
using Live2D.Cubism.Core;
using Live2D.Cubism.Rendering;

model.InitializeWithDisableAll(CubismSortingMode.BackToFrontZ);
// per frame
animator.Play(state, 0, normalizedTime);
animator.Update(0);
model.SetParameter("ParamAngleX", 27f);
model.Refresh();
// on disable
model.Release();
```

| 方法 | 行為 |
|---|---|
| `InitializeWithDisableAll(sortingMode = BackToFrontZ)` | 停用所有子物件的 `Behaviour`，再呼叫 `Initialize` |
| `Initialize(sortingMode)` | 設定 sorting mode、卸下 player loop 更新、執行生命週期介面（第 4 節） |
| `Release()` | `CubismModel.OnDisable()` + 對子物件呼叫 `IDisable.Disable()` |
| `SetParameter(id, value)` | `Parameters.FindById(id)`；未知的 id 直接忽略，不報錯 |
| `Refresh()` | 先 `ForceTick()` 再 `LateTick()` |
| `ForceTick()` | `CubismModel.ForceUpdateNow()`（同步） |
| `LateTick()` | 對每個子物件的 `ILateUpdatable` 呼叫 `OnLateUpdate()` |
| `Tick()` | 只呼叫 `CubismModel.Update()`；Host 可呼叫但要小心（見第 9 節） |

Profiler sample 名稱：`Cubism.Tick`、`Cubism.ForceTick`、`Cubism.LateTick`、`Cubism.Refresh`。

### 生命週期介面（`Script/Custom/`）

由修改過的 SDK 元件實作。模型底下的 Host 元件也可以實作它們，加入
`Initialize` / `Release` / `LateTick` 流程。

| 介面 | Namespace | 呼叫者 | SDK 實作者 |
|---|---|---|---|
| `IAwakable.OnAwake()` | `Live2D.Cubism.Core` | `Initialize` | `CubismPhysicsController` |
| `IEnable.Enable()` | `Live2D.Cubism.Core` | `Initialize` | Render、Motion、Fade、Pose、Expression controller |
| `IResetable.OnReset()` | `Live2D.Cubism.Core` | `Initialize` | `CubismHarmonicMotionController` |
| `IStartable.OnStart()` | `Live2D.Cubism.Core` | `Initialize` | EyeBlink、Look、Mouth、HarmonicMotion、Physics、Mask controller |
| `IDisable.Disable()` | `Live2D.Cubism.Core` | `Release` | `CubismRenderController`、`CubismMotionController` |
| `ILateUpdatable.OnLateUpdate()` | `Live2D.Cubism.Framework` | `LateTick`、`CubismUpdateController` | 所有 SDK 的 `ICubismUpdatable` 實作者 |
| `IUpdatable.OnUpdate()` | `Live2D.Cubism.Core` | 本套件中沒有 | `CubismMotionController` |
| `IDestroyable.Destroy()` | `Live2D.Cubism.Core` | 本套件中沒有 | `CubismMaskController` |

`ILateUpdatable` 另外要求 `ExecutionOrder`、`NeedsUpdateOnEditing`、`HasUpdateController`。

### Id

| Id | 來源 | 使用者 |
|---|---|---|
| Parameter id | 在 Cubism Editor 製作；`CubismParameter.Id` | `SetParameter`、`Parameters.FindById` |
| Animator state 名稱 | 模型的 Animator Controller | `Animator.Play`（Unity API） |

### 事件

SDK 的 `CubismModel.OnDynamicDrawableData` 與 motion handler；見官方文件。
這一層沒有新增事件。

---

## 6. 存讀檔

This plugin does not expose a host-facing save/load/export/import path.

---

## 7. 製作資料

| 資產 | 產生方式 |
|---|---|
| 模型 prefab、`.moc3` 資產、motion clip、`.fadeMotionList` | 匯入含 `.model3.json` 的資料夾時由 Cubism importer 產生 |
| `CubismFadeMotionList` | `CreateAssetMenu`：`Live2D Cubism/Fade Motion List` |
| `CubismMaskTexture` | `CreateAssetMenu`：`Live2D Cubism/Mask Texture` |
| Animator Controller for Cubism | 選單：`Assets/Create/Live2D Cubism/Animator Controller for Cubism` |

一般流程：

1. 把匯出的 Cubism 模型資料夾（`.model3.json`、`.moc3`、貼圖、motion）複製到 Host 專案。
2. 讓 importer 產生 prefab；把 prefab 放在某個 Host 元件底下。
3. 在該元件中：啟用時呼叫 `InitializeWithDisableAll`，每幀呼叫 `Refresh`，停用時呼叫 `Release`。
4. 等比縮放 prefab（第 2 節）。

---

## 8. 慣例

- Custom 介面放在 `Live2D.Cubism.Core`；`ILateUpdatable` 留在 `Live2D.Cubism.Framework`，
  因為它取代的是 SDK 的 `ICubismUpdatable`。
- 修改過的 SDK 元件把 Unity 訊息轉給公開方法，例如 `Start() => OnStart()`、
  `OnEnable() => Enable()`。

---

## 9. 不要直接呼叫

| API | 原因 | 改用 |
|---|---|---|
| `CubismModel.Update()` / `OnEnable()` / `OnDisable()` | 只為了 `CubismExtension` 才改成 public | `Tick` / `Initialize` / `Release` |
| 每幀只呼叫 `Tick()` | `Initialize` 之後沒有任何東西排入 core 更新，所以單獨呼叫 `Update()` 沒有東西可讀（推測） | `Refresh()` |
| `CubismModel.IsAttachedModelUpdate` | 由 `Initialize` 設定 | `Initialize` |
| `ICubismUpdatable` | 本套件中不存在 | `ILateUpdatable` |

---

## 10. 已知限制

- `CubismEyeBlinkController.OnLateUpdate` 與 `CubismParameterStore.Save/RestoreParameters` 在元件停用時仍會直接 return，
  所以 `InitializeWithDisableAll` 之後，眨眼與 parameter store 都不會作用。
- `LateTick` 依 `GetComponentsInChildren` 的順序執行；不會像 `CubismUpdateController` 那樣依 `ExecutionOrder` 排序。
  每次呼叫擴充方法也都會配置新的元件陣列。
- `CubismMotionController.OnUpdate`（`IUpdatable`）不會被 `Refresh` 呼叫；搭配
  `InitializeWithDisableAll` 使用它的 Host 必須自行呼叫（推測）。
- `CubismRenderer.Material` 讀寫的是 `MeshRenderer.sharedMaterial`；修改它會改到所有使用該材質的模型的共用材質（推測）。
- `CubismRenderController` 每次 `OnLateUpdate` 只重新套用 multiply color；screen color 只在初始化時套用，
  由模型驅動的 blend color handler 也被註解掉了。
- `CubismPhysicsController.OnLateUpdate` 使用 `Time.deltaTime`；同一幀呼叫 `Refresh` 超過一次，
  physics 也會推進超過一次（推測）。
