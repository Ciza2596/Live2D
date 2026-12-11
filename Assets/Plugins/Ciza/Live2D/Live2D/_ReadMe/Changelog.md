# Live2D Changelog

> 狀態：Ongoing
> 套件：`com.ciza.live2d`
> 新的在上。`package.json` 版本一直是 `0.0.1`，以「日期（短 commit hash）」標示。
> Breaking change 一定附遷移方式。

---

## 2026-12-11 (9a23aef)

新增 `_ReadMe/` 時的基準。本條目沒有程式改動。

- Cubism SDK for Unity 5-r.3，為手動驅動而修改（見 `Feature/Architecture.md` 第 6 節）。
- Host API：`CubismExtension`（`InitializeWithDisableAll`、`Initialize`、`Release`、`SetParameter`、
  `Tick`、`ForceTick`、`LateTick`、`Refresh`）與 `Script/Custom/` 的生命週期介面。
- **Breaking**（相對於上游 SDK）：`Live2D.Cubism.Framework.ICubismUpdatable` 改名為 `ILateUpdatable`。
  - 遷移：依上游 SDK 寫的程式把 `ICubismUpdatable` 換成 `ILateUpdatable`（namespace 與成員相同）。
- Host 可能察覺的、與上游 SDK 的行為差異：
  - `CubismRenderer.Material` 使用 `sharedMaterial`。
  - `CubismRenderController` 每次更新都套用 multiply color；執行期不會重新套用 screen color。
  - 數個 controller 在元件停用時仍會執行 `OnLateUpdate`。
- 新增：`_ReadMe/`（`_Index.md`、`Usage.md`、`Feature/Architecture.md`、`Changelog.md`）。
