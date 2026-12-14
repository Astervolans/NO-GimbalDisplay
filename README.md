# Gimbal Display —— 核选项（Nuclear Option）炮塔指向范围显示

[![Release](https://img.shields.io/github/v/release/Astervolans/NO-GimbalDisplay?style=flat-square)](https://github.com/Astervolans/NO-GimbalDisplay/releases)
[![License](https://img.shields.io/github/license/Astervolans/NO-GimbalDisplay?style=flat-square)](LICENSE)
[![Downloads](https://img.shields.io/github/downloads/Astervolans/NO-GimbalDisplay/total?style=flat-square)](https://github.com/Astervolans/NO-GimbalDisplay/releases)

一个 **纯客户端** 的 BepInEx 5 插件：在游戏内实时显示你当前控制的炮塔的**指向范围（机械射界 / gimbal envelope）**；
当你同时控制多个炮塔（同一武器挂架上的多联装、或整车的全部炮塔）时，显示它们指向范围的**并集**。

![HUD 面板](docs/panel-preview.png)

![HUD 无穷远投影](docs/hud-preview.png)

> 预览图由 `tools/make_preview.py` 用模组自己的几何算法生成（示意载具为 AH-99 的 30mm 炮塔 + 右舷炮塔），
> 不是游戏截图。实机渲染风格与游戏中一致：细线、低透明度、无遮挡感。

---

## 功能

- **当前炮塔的指向范围**：读取游戏里每座炮塔的真实机械极限（水平半射界 `traverseRange`、俯仰下限/上限
  `minElevation` / `maxElevation`），并叠加 `Turret.firingCones`（射击锥：限制只能打某个锥内，
  或禁止打进某个锥内——游戏在移动炮塔前会先用它钳制瞄准向量），以载具机体坐标系绘制：
  - **HUD 无穷远投影**：包线按"方向"投影到屏幕，像游戏自带的俯仰刻度线一样只跟随机头姿态、
    不随位置产生视差；线路只提交给玩家相机，因此不会出现在 MFD / 武器摄像头画面里；
  - **绘制顺序**：线条画在 ScreenSpaceOverlay 画布上（`sortingOrder` 取"所有活动 Overlay 画布的最低值 − 1"），
    因此在 **3D 场景/座舱之上**（游戏用第二台座舱相机渲染座舱，DrawMesh 会被它盖住）、
    同时 **在所有原生 HUD 画布之下**，不会挡住仪表；顶点按相机姿态投影、无视差，
    也不会出现在 MFD / 武器摄像头里；
  - **连续线条**：每条折线是一条共享顶点的斜接（miter）带，分段折线（例如受限炮塔的四条边、
    或并集轮廓在两座炮塔交点处的两段）会先按端点方向**拼接成一条链**再画，因此内外边缘在交点处也连续，
    不再使用折角圆盘；5 列顶点渐变（`Overlay.SoftEdges`）做软边，**固定 Additive 混合**，
    `Overlay.Opacity` 控制亮度；
  - 叠加层内容：并集轮廓 + 每座炮塔自己的包线（可选）；
  - HUD 二维图：横轴方位（-180°…+180°），纵轴俯仰（-90°…+90°），填充区域即包线。
- **多炮塔并集**：同一武器站上的多座炮塔（例如双联装）或整车的全部炮塔会被合并成一片区域，
  内部互相覆盖的边被自动裁掉，只留外轮廓。
- **当前指向与火控瞄准点**：面板上画出每座炮塔**此刻的实际指向**（白色十字），
  以及游戏火控算出的**瞄准点**（方框，含提前量/弹道解算 `Turret.aimVector`，不是单纯的目标位置）——
  瞄准点在包线内为绿色，超出包线为红色警告。
- **固定武器也能看懂**：没有炮塔的挂架显示 `0°`（固定前向），3D 里用最小可视尺寸标出方向。
- **跟随原生 HUD 显隐**：直接读取游戏用来开关 HUD 的 `FlightHud` Canvas——暂停/设置界面、全屏地图、
  **orbit / flyby / free 等镜头模式**、设置里的 Hide UI（`PlayerSettings.cinematicMode`）都会一起收起
  （`General.FollowGameHud` 可关）。
- **全部可配置**：显示模式、半径、线宽、颜色、透明度、网格、面板位置/缩放/独立开关、语言（自动 / 英文 / 中文）、按键。
- **不改游戏**：只读游戏状态。不修改武器数值、不发送网络包、不影响他人。

---

## 安装

**发布包**：见 [Releases](https://github.com/Astervolans/NO-GimbalDisplay/releases)，下载 `NO-GimbalDisplay.zip`
（里面只有一个 `GimbalDisplay.dll`）；也可以本地执行 `./build.ps1 -Deploy` 直接编译并安装。
然后按下面第 2 步放置文件即可。

1. 给 Nuclear Option 安装 **BepInEx 5（x64, Mono）**：
   - 推荐直接用社区整合包 `BepInExPack_NuclearOption`（5.4.23.x）；
   - 手动安装时把 BepInEx 解压到游戏根目录（`NuclearOption.exe` 所在处），先启动一次游戏生成目录结构。
2. 把 `GimbalDisplay.dll` 放入：

   ```
   <游戏目录>/BepInEx/plugins/GimbalDisplay/GimbalDisplay.dll
   ```

   （`plugins` 下的子文件夹名随意。）
3. 启动游戏。进入座舱/驾驶载具后，屏幕左下角出现面板；默认 **F7** 开关显示，**F9** 输出诊断信息到日志。

   启动日志里应出现：

   ```
   [Info : BepInEx] Loading [Gimbal Display 1.0.0]
   [Info :Gimbal Display] Gimbal Display 1.0.0 loaded. Game fields: ok; language: Chinese
   ```

> 卸载：删除 `BepInEx/plugins/GimbalDisplay` 目录和 `BepInEx/config/com.gimbaldisplay.nuclearoption.cfg` 即可。

---

## 使用

| 按键 | 作用 |
| --- | --- |
| `F7` | 显示 / 隐藏整个叠加层（可在配置里改键） |
| `F9` | 把当前载具、武器站、每座炮塔的极限与绑定到的字段写入 `BepInEx/LogOutput.log` |

### 显示谁

- `Scope.Source = Player`（默认）：你自己驾驶/训练的飞机。
- `Scope.Source = Camera`：摄像机当前跟随的载具——**任何**载具（用 Playable Vehicles / Ground Forces 这类
  模组开车、或者观战时很好用），此时总是显示该载具上的**全部炮塔**。

### 显示哪些炮塔

`Scope.Mode`：

- `Auto`（默认）：当前**选中的武器站**上的炮塔；如果该站没有炮塔，则退回显示整机全部炮塔。
- `CurrentStation`：只看当前选中的武器站。
- `AllTurrets`：整台载具所有炮塔的并集。

武器站来自游戏 HUD 的当前武器选择（切换武器时面板会立刻跟着变）。

---

## 配置

配置文件：`BepInEx/config/com.gimbaldisplay.nuclearoption.cfg`（首次启动生成）。

| 段 | 键 | 默认 | 说明 |
| --- | --- | --- | --- |
| General | `Enabled` | `true` | 总开关 |
| General | `ToggleKey` | `F7` | 显示/隐藏 |
| General | `DumpKey` | `F9` | 输出诊断 |
| General | `PanelKey` | `F6` | 只切换左下角二维面板（写入 `Panel.DrawPanel`） |
| General | `FollowGameHud` | `true` | 跟随原生 HUD：暂停/设置、全屏地图、orbit/flyby 等镜头、Hide UI（cinematic）时一起隐藏 |
| General | `Language` | `Auto` | `Auto` / `English` / `Chinese`（中文需要系统里装有中文字体，否则自动回退英文） |
| General | `DumpOnStart` | `false` | 每次进入载具时自动 dump 一次 |
| General | `VerboseLogging` | `false` | 重建/切换时写日志 |
| Scope | `Source` | `Player` | `Player` / `Camera` |
| Scope | `Mode` | `Auto` | `Auto` / `CurrentStation` / `AllTurrets` |
| Scope | `IncludeDisabledTurrets` | `false` | 是否包含已失效（被打掉）的炮塔 |
| Scope | `FallbackYawHalfRange` | `180` | 读不到游戏字段时使用的后备射界 |
| Scope | `FallbackElevationMin` | `-10` | 同上（俯角） |
| Scope | `FallbackElevationMax` | `60` | 同上（仰角） |
| Overlay | `DrawOverlay` | `true` | 包线叠加层总开关 |
| Overlay | `HudLinePixels` | `8` | HUD 外边缘线宽（像素）；内嵌细边自动更细 |
| Overlay | `Opacity` | `1.0` | HUD 线条亮度倍率（Additive 下缩放 RGB；0 = 不可见） |
| Overlay | `SoftEdges` | `true` | 线条两缘按顶点渐变淡出（Additive 下用 RGB 渐变实现软边） |
| Overlay | `ShowTurretOutlines` | `false` | 每座炮塔自己的包线（暗色） |
| Overlay | `ShowGrid` | `true` | 二维面板里的参考网格（默认每 45° 一格，含 0° 轴） |
| Overlay | `GridAzStep` / `GridElStep` | `45` | 网格间隔（度），0 = 关闭 |
| Panel | `DrawPanel` | `true` | 左下角二维面板是否可见（`F6` 也可切换） |
| Panel | `PanelScale` | `0.81` | 面板缩放（自动乘屏幕高度/1080） |
| Panel | `PanelCenterX` / `PanelCenterY` | `0.4977` / `0.0704` | 面板**中心**在屏幕上的比例位置（0…1，X 从左、Y 从下） |
| Panel | `ShowTargets` | `true` | 火控瞄准点方位与「是否在包线内」 |
| Colors | `LineColor` … `WarningColor` | `0,1,0,1` | `r,g,b,a`（0–1）或 `#RRGGBBAA` |
| Advanced | `ScanInterval` | `0.1` | 炮塔扫描间隔（秒） |
| Advanced | `OverlayTest` | `false` | 诊断：画布混合/排序测试并保存 `overlay-test.png` |
| Advanced | `PanelTest` | `false` | 诊断：用合成数据画二维面板（不依赖载具） |

颜色项：`LineColor`（并集轮廓与单炮塔轮廓共用，单炮塔自动调暗）、`GridColor`、`FillColor`、
`PanelColor`（面板底色）、`AccentColor`（标题/高亮）、`WarningColor`（超出包线）。

> 面板以**中心点**定位，`PanelCenterX/Y` 是 0…1 的比例（与分辨率无关），例如 `0.5/0.5` 就是屏幕正中。
> 面板宽高由内容自动测量，中英文都不会被截断；`PanelScale` 控制整体缩放。

---

## 工作原理

### 1. 数据来源

游戏里每个炮塔是一个 `Turret` 组件，被武器站 `WeaponStation` 持有（`WeaponStation.Turrets`）。
机械极限存放在三个私有字段里（通过 Harmony `AccessTools` 绑定，不修改它们）：

| 字段 | 含义 |
| --- | --- |
| `traverseRange` | 水平半射界（度，对称）。`360` 表示可以整圈旋转 |
| `minElevation` | 俯仰下限（度，上仰为正，负值即俯角） |
| `maxElevation` | 俯仰上限（度） |

这三个值与游戏自己的炮塔控制代码完全一致（它把炮塔本地 Y 欧拉角限制在 `±traverseRange`，
俯仰枢轴本地 X 欧拉角限制在 `[-maxElevation, -minElevation]`，即上仰为负 X 旋转）。

炮塔的「零位方向」通常是其**父节点（炮塔座）的 +Z**。由于炮塔可能斜着安装在机体上（侧舷炮、尾炮、
直升机颏部炮塔等），我们记录父节点相对**载具根节点**的旋转，得到一个正交基 (Right, Up, Forward)：

```
d(yaw, pitch) = Forward·cos(yaw)cos(pitch) + Right·sin(yaw)cos(pitch) + Up·sin(pitch)
```

并据此把包线当作该基下的一个"球面矩形"：`|yaw| ≤ traverseRange`，`minElevation ≤ pitch ≤ maxElevation`。

但少数 mod 炮塔会把俯仰枢轴挂在一个带**静止旋转**的中间节点下（例如 Aryx Swivel Gunpod 的
`Gun_Cradle` 绕 X 转 -90°）。这时零仰角时的炮管方向并不是父节点的前向，而是俯仰枢轴父节点
（`Elevator_Servo.parent`）的前向——在父节点基下表现为 Up。旧实现只按父节点 Forward 计算，
会把整条包线错误地转到后方/侧方。现在额外记录**零仰角基准** Baseline（俯仰枢轴父节点前向，
去掉当前 yaw 后转到载具空间），方向公式改为：

```
d(yaw, pitch) = R_yaw(Up, yaw) · R_x(Right, -pitch) · Baseline
```

普通炮塔的 Baseline 就是 Forward，行为不变。`F9` 诊断行里的 `baseline=(x,y,z)` 可用来确认。

#### 射击锥（firingCones）

游戏在把炮塔转向目标之前，会先调用 `FiringConeChecker.VectorWithinFiringCones(firingCones, aim, out nearest)`
把瞄准向量钳制到允许范围内。每个 `FiringCone` 是围绕某个节点 `forward` 的圆锥：

- `exclusion = false`：只能瞄准**锥内**（超出就钳到锥面）；
- `exclusion = true`：**锥内是禁区**（通常用来禁止炮口指向自己的舰体/机身）。

所以真正的可打范围 = 机械包线 ∩ 所有锥体约束。插件把每个锥的轴换算到载具坐标系后参与判断：
栅格、二维图、包线轮廓都按这个联合条件生成；锥面本身也是包线的一部分（画成圆弧），
所以"禁区被挖掉一块"能直接看出来。

### 2. 并集

- **栅格化**：在载具坐标系里铺 240×120 的方位/俯仰网格（1.5°/格），逐格判断是否落在**任一**炮塔的球面矩形内。
  这同时用于 HUD 二维图和 3D 填充。
- **轮廓**：每个炮塔矩形的四条边——两条等方位弧（子午线）和两条等俯仰弧（小圆）——按 1° 采样；
  采样点若落在**另一座**炮塔内部则丢弃，剩下的连成若干条折线，即并集的外轮廓。
  完全相同（同挂架双联装）的炮塔只画一次；完全被包住的炮塔不会产生多余线条。
- **HUD 双线外缘**：并集轮廓外圈按 2.4 px 加粗；再沿球面法向往**覆盖区域内**收 0.45°，
  生成一条更细的内嵌线。内嵌方向由"探测点是否落在覆盖内"判断，凹角处取相邻边法向平均，
  所以禁区（exclusion cone 挖出的洞）也会得到正确的内嵌边。
- **网格**：只在二维面板里按方位/仰角网格绘制（HUD 上不画填充和网格）。

### 3. 渲染

- 叠加层：ScreenSpaceOverlay 画布 + 自绘 `MaskableGraphic`（`Hidden/Internal-Colored`，固定 Additive）：
  - 游戏用**第二台座舱相机**（`CameraStateManager.cockpitCamRender`，见 `CameraCockpitState.EnterState`）
    单独渲染座舱，所以 `Graphics.DrawMesh` 在主相机上的线条会被它盖住；Overlay 画布在**所有相机之后**
    合成，因此座舱结构/机体永远不会遮挡包线；
  - 原生 HUD 同样全是 ScreenSpaceOverlay 画布（场景里 `m_RenderMode = 0`，排序 0/1/2/3/10/11/20），
    本模组的画布每帧取"当前活动 Overlay 画布的最小 sortingOrder − 1"（同 sortingLayer），
    所以始终在所有原生 HUD 之下；2D 面板是 IMGUI，不受影响；
  - 只按主相机姿态投影（没有位置），所以不会出现在 MFD / 武器摄像头里、无视差；
  - 线条是沿着折线逐点求**角平分线斜接偏移**的连续带（5 列顶点渐变做软边，斜接限制 2.5），
    相邻线段的顶点共享，内外边缘在折角处完全连续；不再有折角圆盘；
  - **端点拼接**：同一层里端点方向相距 ≤ 0.06 弧度（约 3.4°，覆盖 1°–2° 采样步长）的折线会按端点
    首尾相接成一条链再画，解决受限炮塔的四条边、并集轮廓在不同炮塔交点处的断口；
    绕到相机背后的闭合轮廓不做拼接，避免跨屏连错；
  - 混合固定为 **Additive**（`One / One`），`_SrcBlend/_DstBlend` 在 `Hidden/Internal-Colored`
    上直接生效；`Overlay.Opacity` 缩放 RGB（Additive 下 alpha 不起作用）；
  - `Advanced.OverlayTest` 会用两个测试画布（线条在下、半透明红块在上）截图验证混合与排序。
- 2D：IMGUI 面板 + 一张由并集栅格生成的 `Texture2D`（只在包线/配置变化时重建）；
  面板不再显示任何角度数字与机头标记，只有 **45° 参考网格**（45°/90°/135° 等，含 0° 轴）；
  白十字是每座炮塔当前指向，方框是火控瞄准点，每帧更新。面板以中心点定位、宽高由文本自动测量，中英文都不截断。
- 几何只在**炮塔集合、极限或炮塔座姿态变化**时重建（默认 10 Hz 扫描一次），每帧只更新指向标记，
  对帧率影响可以忽略。

### 4. 与原生 HUD 同步

游戏用 `FlightHud.EnableCanvas(bool)` 统一切换 HUD，它直接把 HUD Canvas 的 GameObject 关掉。
只要 `General.FollowGameHud = true`，本模组就读取这个 Canvas 的实际状态，并叠加：

- `PlayerSettings.cinematicMode`（设置里的 Hide UI / 电影模式）
- `GameplayUI.GameIsPaused`（暂停 / 设置 / 排行榜）
- `DynamicMap.mapMaximized`（全屏地图）

因此 orbit、flyby、free、selection 等镜头以及设置界面里，叠加层和面板都不会再出现。

---

## 兼容性与已知限制

- **目标游戏版本**：直接在**游戏自带的** `Assembly-CSharp.dll`（Unity 2022.3.62，游戏 0.34.x）上编译，
  所以用到的成员（`Turret.traverseRange/minElevation/maxElevation`、`WeaponStation.Turrets`、
  `CombatHUD.GetWeaponStation()` 等）都是实机签名，不存在"照着社区模组猜"的部分。
  游戏若改版重命名字段，插件不会崩溃：日志会列出未绑定项，并可用 `Scope.Fallback*` 继续显示，
  随后更新别名列表即可。
- **不含遮挡与视场**：只算"机械行程 + 射击锥"，不含建筑/机体遮挡、导引头视场、武器射程。
- **火控瞄准点**：取自游戏已算好的 `Turret.aimVector`（只读，不会干扰火控）。没有解算结果时
  （例如没有目标），面板只显示当前指向，不显示瞄准点。
- **射击锥的节点**：锥轴取 `FiringCone.transform.forward` 在扫描时刻的方向（10 Hz）。若某个锥被挂在
  炮塔自身节点下、跟着炮塔一起转，它的禁区会随炮塔转动（最多滞后一个扫描周期）。
- **固定武器**：没有炮塔的挂架没有"射界"可言，显示为 `0°`。
- **载具范围**：默认只认玩家自己的飞机；地面载具/舰船请把 `Scope.Source` 设为 `Camera`
  （配合能让你驾驶它们的模组）。
- **多人游戏**：纯本地渲染，不存在同步问题；但如果你加入要求 mod 列表一致的服务器，请遵循其规则
  （本插件不修改版本号）。
- **验证状态**：数学部分 406 项自动测试（含射击锥、无穷远投影、并集、内嵌边）；插件用游戏自带程序集编译通过；
  已在实机启动验证 BepInEx 能加载插件、极限与射击锥字段全部绑定成功、HUD 投影网格自检通过、没有异常。
  **进入任务后的显示效果仍需你实际飞一次**，首次使用建议按 `F9` 看一眼诊断输出（极限值是否合理、
  `cones=` 是否为 0）。

---

## 排错

1. 先看 `BepInEx/LogOutput.log`（整合包默认会额外开一个控制台窗口）。
   启动时应能看到：

   ```
   [Info   :   BepInEx] Loading [Gimbal Display 0.0.1.13]
   [Info   :Gimbal Display] UI language: Chinese (mode=Auto, systemLanguage=ChineseSimplified, culture=zh-CN)
   [Info   :Gimbal Display] Overlay shader: Hidden/Internal-Colored (additive)
   [Info   :Gimbal Display] HUD overlay ready (shader: Hidden/Internal-Colored (additive), blend: Additive, soft edges: on, self-test vertices: 15)
   [Info   :Gimbal Display] Gimbal Display 0.0.1(13) loaded. Game fields: ok
   ```

2. **面板完全不出现**
   - `Game fields: not all bound` → 查看紧跟的 `Could not bind game field:` 警告；
   - 按 `F7` 确认没有被隐藏；确认 `General.Enabled = true`；
   - 确认 `Scope.Source`：`Player` 需要你正在驾驶飞机。
3. **看不到包线、面板却在** → 检查 `Overlay.DrawOverlay`；游戏原生 HUD 隐藏时（暂停/设置、全屏地图、
   orbit/flyby 镜头、`PlayerSettings.cinematicMode`）看不到是**设计行为**（`General.FollowGameHud` 可关）。
4. **极限值看起来不对** → 按 `F9`，把日志里的 dump 段（每座炮塔的 `limits=` / `fromGame=`）发出来。
5. **中文显示成方块** → 系统缺少 CJK 字体，日志会提示并回退英文；可在 `Language` 手动改成 `English`。

诊断输出示例：

```
=== GimbalDisplay diagnostic dump ===
unit: AH-99 Tarantula(Clone)  unitName: AH-99 Tarantula  disabled: False
weapon: 30mm Turret  mode: Auto  source: Player  overlay: True
hud visibility: visible=True paused=False cinematic=False map=False hudCanvas=True flightCanvas=True
weapon stations: 3
  [0] 30mm Turret  turrets=1  <selected>
  [1] AGM-1  turrets=0
turret snapshots: 1
  [0] Turret parent=Hardpoint_Chin limits=+/-120 az, -60..20 el fromGame=True frameError=0 cones=1 fc-aimpoint=2400m
```

---

## 从源码构建与测试

构建插件需要 .NET SDK（6.0 及以上；本项目在 10.0 上验证）**和已安装 BepInEx 的游戏本体**
（编译时引用游戏自带的 `Assembly-CSharp.dll`、UnityEngine 模块和 `BepInEx.dll`）。

```powershell
# 1) 完全不进游戏、也不需要游戏本体：核心数学 406 项 + 编译检查（Unity 2021.3 API + 类型桩）
./build.ps1 -Check

# 2) 构建并部署（自动从注册表/Steam 库目录找到游戏，复制到 BepInEx/plugins/GimbalDisplay）
./build.ps1 -Deploy

# 3) 或者只用 dotnet，手动指定游戏目录
dotnet build src/GimbalDisplay/GimbalDisplay.csproj -c Release -p:GameDir="D:\SteamLibrary\steamapps\common\Nuclear Option"
```

输出：`src/GimbalDisplay/bin/Release/GimbalDisplay.dll`（`build.ps1 -Deploy` 会复制一份到 `dist/` 并部署到游戏）。

> 编译时对游戏的依赖只是**引用**（`Private=false`，不会把游戏 DLL 打进产物）；
> 产物只依赖 `Assembly-CSharp`、UnityEngine 模块、`BepInEx`、`0Harmony`，这些都是游戏/BepInEx 自带的。

只想跑数学测试：

```powershell
dotnet run --project tests/CoreTests            # 打印并通过/失败，非零退出码表示失败
python tools/make_preview.py                    # 重新生成 docs/ 下的预览图（需要 Pillow）
```

### 目录结构

```
src/GimbalDisplay.Core/     纯数学：向量、炮塔极限、球面矩形、并集栅格/轮廓/网格（无 Unity 依赖，可单测）
src/GimbalDisplay/          BepInEx 插件：反射绑定、会话、HUD 投影、IMGUI 面板、诊断
tests/CoreTests/            控制台测试 + ASCII 包线图 + 预览数据导出
tools/StubCheck/            无游戏时的编译检查工程（Unity 2021.3 API + 游戏类型桩）
tools/ApiProbe/             元数据探针：读游戏 Assembly-CSharp 的类型/成员，校验插件产物引用
tools/make_preview.py       文档预览图
docs/                       预览图
```

---

## 许可

MIT。Nuclear Option 是 Shockfront Studios 的商标，本模组非官方、与开发商无关联。
字段名参考自社区开源模组公开的用法，未包含任何游戏资源。

---

## English

**Gimbal Display** is a client-side BepInEx 5 plugin for *Nuclear Option* that visualises the mechanical
pointing envelope of the turrets the player currently controls — the selected weapon station's
turrets, or every turret on the vehicle — and the **union** of those envelopes when several turrets
are slaved together. It reads the game's own `Turret.traverseRange`, `minElevation`, `maxElevation`
and `firingCones`, rasterises the union in vehicle space, and draws:

- **a HUD overlay at infinity** — a `ScreenSpaceOverlay` canvas sorted below the game's HUD canvases
  (and therefore above the 3D scene and the separate cockpit camera), with additive blending, a thick
  outer edge and a thin inset edge. It only follows the player camera, so it never appears in MFD or
  weapon-camera renders and does not move with the airframe's position.
- **a compact 2D azimuth / elevation panel** — the union fill, a 45° reference grid, a white cross for
  every turret's current pointing direction and a square for the game's fire-control aim point
  (`Turret.aimVector`, lead / ballistic solution), green inside the envelope and red outside. No
  numeric angle read-outs are shown.

When the game's own HUD is hidden (pause / settings, full-screen map, Hide UI, orbit / flyby / free
cameras) the overlay is hidden too. Nothing is modified server-side; the plugin is read-only and does
not send network traffic.

### Install

1. Install **BepInEx 5 (x64, Mono)** into the Nuclear Option folder.
2. Download `NO-GimbalDisplay.zip` from
   [Releases](https://github.com/Astervolans/NO-GimbalDisplay/releases), extract `GimbalDisplay.dll`
   and copy it to `<game>/BepInEx/plugins/GimbalDisplay/GimbalDisplay.dll`.
3. Launch the game. Default keys: `F7` toggles the HUD overlay, `F6` toggles only the 2D panel,
   `F9` writes a diagnostic dump to the BepInEx log.

### Default appearance

The defaults match the current configuration: HUD line width `8` px, per-turret outlines off, grid
on at 45°, panel scale `0.81`, panel centred at `0.4977 / 0.0704`, line colour `0,1,0,1`, panel
colours as listed in the configuration table above. `Overlay.Blend` does not exist — the overlay is
fixed to additive blending (game shaders otherwise ignore runtime blend changes).

### Build and test

```powershell
./build.ps1 -Deploy   # build against the installed game and deploy to BepInEx/plugins/GimbalDisplay
./build.ps1 -Check    # 406 geometry tests + compile check against stubs, no game needed
```

Source code is MIT-licensed and unobfuscated. This mod was created with substantial AI assistance
(declared to NOMNOM as `isAiAssisted: True`). Nuclear Option is a trademark of Shockfront Studios;
this mod is unofficial and not affiliated with them.


