# Changelog

## 0.0.1 (build 13)

- **修复 mod 炮塔指向范围错误**（如 Aryx Swivel Gunpod）：当俯仰枢轴挂在带静止旋转的中间节点下
  （其零仰角前向不是炮塔父节点的前向）时，旧实现把零仰角方向当作父节点 Forward，导致整条包线
  被转到后方/侧方。现在从俯仰枢轴父节点的前向计算**零仰角基准** Baseline，方向按
  `R_yaw(Up, yaw)·R_x(Right, -pitch)·Baseline` 生成；普通炮塔的 Baseline = Forward，行为不变。
- 诊断 dump 的炮塔行增加 `baseline=(x,y,z)`，便于确认基准方向。
- 新增覆盖该布局的核心测试（共 427 项）。
- Release 改为 `v0.0.1.13`（NOMNOM manifest 同步到该版本）。

## 0.0.1 (build 12)

- **删除机头指向符号**（W 标记及之前的菱形/文字）：面板只保留纯 45° 参考网格，机头 0° 轴
  作为普通网格线存在。
- **外观默认值改为当前配置**：`HudLinePixels = 8`、`ShowTurretOutlines = false`、
`PanelScale = 0.81`、`PanelCenterX/Y = 0.4977 / 0.0704`、`LineColor = 0,1,0,1`、
  网格 45°（`ShowGrid = true`）；旧默认值（2.4/0.95/0.12/0.16/30°）自动迁移。
- **发布方式**：只保留一个新的 GitHub Release，附件为一个压缩包 `NO-GimbalDisplay.zip`，
  解压后仅含 `GimbalDisplay.dll`；旧 release 已删除。

## 0.0.1 (build 11)

- **机头标记改为 W 形飞机基准符号**（不再显示 NOSE / 机头文字与菱形）。
  符号在运行时生成一张带抗锯齿的白色 W 贴图，绘制时用强调色着色，位于方位 0 / 俯仰 0。
- 文档预览与面板预览图同步改为 W 符号。

## 0.0.1 (build 10)

- **二维面板重排**：删除 `AZ 240° EL -44°...-1°`、每炮塔极限、`AIM 000°` 等所有具体角度数字行；
  面板只保留标题/炮塔数、包围图、武器名与瞄准点状态。
- **参考网格**：包围图改为全幅 45° 网格（45°/90°/135° 等），不再只画在覆盖区域内；
  0° 方位/俯仰轴线加粗并标出**机头指向**（菱形 + NOSE/机头）。
- `GridAzStep` / `GridElStep` 默认改为 45°，旧默认 30° 自动迁移；`ShowGrid` 仍可关闭。
- 新增 `Advanced.PanelTest` 诊断：不依赖载具，用合成数据画出面板供检查。
- 文档预览图按新面板重绘。

## 0.0.1 (build 9)

- **轮廓断口修复**：线条轮廓常由多段 polyline 组成（受限炮塔的四条边、并集轮廓在两座炮塔
  交点处被切开的两段、内嵌轮廓的分段），之前每段各自平头绘制，交点处内外边缘会断开。
  现在同一层里端点方向相距 ≤ 0.06 弧度（约 3.4°，覆盖 1°–2° 的采样步长）的折线会
  按端点首尾拼接成一条链再做斜接，内外边缘在交点处连续。
- 绕到相机背后的闭合轮廓不做拼接（避免跨屏连错）。

## 0.0.1 (build 8)

- **回到 Overlay 画布**：游戏在座舱视角下用**第二台相机**（`cockpitCamRender`）渲染座舱，
  所以 DrawMesh 到主相机的线条总会被它盖住；改为 ScreenSpaceOverlay 画布后，
  线条在**所有相机之后**合成，座舱再也不能遮挡。
- **不盖原生 HUD**：场景里原生 HUD 全是 ScreenSpaceOverlay 画布（`m_RenderMode = 0`，排序 0–20），
  本模组的画布每帧取"活动 Overlay 画布的最小 sortingOrder − 1"（同 sortingLayer），
  因此始终位于原生 HUD 之下。
- **折角连续**：删除折角圆盘；每条折线改为共享顶点的斜接（miter）连续带，
  内外边缘在折角处完全连续（斜接限制 2.5，避免尖角飞刺）。
- **混合固定 Additive**（`One / One`），`Overlay.Blend` 选项移除；默认边框颜色改为 `0,1,0,1`。
- `Overlay.Opacity` 在 Additive 下缩放 RGB；`Overlay.SoftEdges` 的 5 列渐变改为 RGB 渐变软边。
- `Advanced.OverlayTest` 改为两个测试画布：线条在下、半透明红块在上，截图验证混合与排序。

## 0.0.1 (build 7)

- **座舱遮挡修复**：材质改用游戏内置的 `Hidden/Internal-Colored`（`Debug.DrawLine` 用的 shader），
  它带 `_ZTest` 属性；现在设置 `_ZTest = Always`、`_ZWrite = Off`，座舱结构与机体不会再盖住包线。
  0.0.1(6) 用的 URP 粒子 shader 没有 `_ZTest`，只能靠近平面距离规避，仍会残留遮挡。
- **Screen / Additive 真正可用**：`Hidden/Internal-Colored` 的 `_SrcBlend/_DstBlend` 会生效，
  三档在 DrawMesh 路径下实测亮度 0.369 / 0.456 / 0.460（可热切换），顶点色也确认生效。
  之前"混合无效"的结论是 URP 粒子 shader 的特性，不适用于当前 shader。
- 恢复 `Overlay.Blend`（`Alpha` / `Screen` / `Additive`）；`Advanced.OverlayTest` 现在会用
  测试相机把三档各画一遍并打印亮度，还会画一个 URP 对照物。
- 本地 Unity 确认为 2022.3.62f2c1（与游戏 2022.3.62f2 同版本）；当前方案不需要自定义资源包，
  代码里也不再带未使用的 AssetBundle 路径。

## 0.0.1 (build 6)

- **绘制方式改为 `Graphics.DrawMesh`（只提交给主相机）**：线条走渲染管线、透明队列与近平面放置，
  因此位于**原生 HUD 之下**（原生 HUD 是后合成的 Overlay 画布），也不会被座舱结构/机体遮挡；
  MFD 与武器摄像头相机不收该网格。
- **折角修复**：线段之间在转角/端点补一个径向渐变的圆盘关节，尖锐转角和线条端头不再缺口；
  平滑曲线只在两端补点，避免几何量爆炸。
- **软边抗锯齿保留**：5 列顶点色渐变让两缘淡出，`Overlay.SoftEdges` 可关。
- **移除 `Overlay.Blend`**：三种方式实测（Overlay 画布材质、DrawMesh 相机、`Graphics.Blit` 到
  RenderTexture）在 `_SrcBlend/_DstBlend` 已写入的情况下渲染结果完全相同，
  游戏自带 shader 不响应运行时混合状态；固定 alpha 混合 + `Overlay.Opacity`。
- `Advanced.OverlayTest` 改为把叠加材质渲染进 RenderTexture、打印亮度并保存
  `overlay-test.png`，用于检查混合/材质是否生效。

## 0.0.1 (build 5)

- **渲染回滚**：HUD 叠加层回到 `ScreenSpaceOverlay` 画布 + 自绘 `MaskableGraphic`（v1.1–1.4 的方案），
  不再用 `Graphics.DrawMesh`。
- **软边抗锯齿**：每条线段用 5 段顶点色渐变把两缘淡出（`Overlay.SoftEdges`，默认开），
  替代无法作用于 Overlay 画布的 MSAA；配合 `Overlay.Opacity` 可调。
- **合并颜色**：`Colors.UnionColor` + `Colors.TurretColor` → `Colors.LineColor`；
  单炮塔轮廓自动取同色并降低 alpha。旧配置里的自定义 `UnionColor` 会被一次性继承。
- **移除 `Overlay.Blend`**：实测在同一场景下 Alpha / Screen / Additive 三张截图逐像素相同——
  Overlay 画布不响应材质混合参数的热切换，游戏里也没有可加载的 additive UI shader，
  因此统一使用 alpha 混合 + 透明度，不再提供无效选项。
- **崩溃修复**：Overlay 画布改为首次进入任务时创建；在插件 `Awake`（chainloader 阶段）创建 UI
  会让游戏原生崩溃（BEX64 / c0000005），已用无插件对照与逐步回退确认。
- 保留 `Advanced.OverlayTest` 诊断：在菜单画一个测试圆环并截图到 `BepInEx/plugins/GimbalDisplay/overlay-test.png`。

## 0.0.1 (build 4)

- **版本号规则**：改为 `发布号(内部构建号)`，显示为 `0.0.1(4)`；`BepInPlugin` 使用合法的
  `0.0.1.4`（BepInEx 要求 `System.Version`），程序集版本同步为 `0.0.1.4`。
- **抗锯齿**：HUD 叠加层不再使用 ScreenSpaceOverlay 画布（它永远在 MSAA/后处理之后绘制），
  改为 `Graphics.DrawMesh` 只提交给玩家相机、绘制在管线内，因此游戏设置的 MSAA（2x/4x/8x）
  与后处理会作用在线条上。也仍只出现在主画面，不进 MFD / 武器摄像头。
- **混合模式**：新增 `Overlay.Blend`（`Alpha` / `Screen` / `Additive`），使用 URP Unlit/Particles
  材质的 `_SrcBlend/_DstBlend` 运行时切换；启动日志会打印实际使用的 shader。
- **透明度**：新增 `Overlay.Opacity`（0…1），Alpha 模式乘 alpha，Screen/Additive 模式压暗颜色。
- 移除 UGUI/Canvas 依赖；启动自检改为构建一段测试网格（日志 `self-test vertices: 4`）。

## 1.4.0

- **修复可见性**：改用游戏真正用来开关 HUD 的 `FlightHud` Canvas（`FlightHud.EnableCanvas`），并叠加
  `PlayerSettings.cinematicMode`（设置里的 Hide UI）。现在暂停/设置界面、全屏地图、**orbit / flyby / free /
  selection 镜头**、以及 Hide UI 时，叠加层与面板都会隐藏；正常飞行时不再被误隐藏。
- **改变内容**：面板不再画原始目标位置，改为画游戏火控算出的**瞄准点**（只读 `Turret.aimVector`，
  含提前量与弹道解算、并已应用射击锥钳制），并给出距离与"是否在包线内"。
- **HUD 样式**：删除填充与网格；改为**粗外缘 + 内侧细边**（沿球面法向收 0.45°，凹角处取相邻边平均），
  颜色改为绿色。二维面板保留填充与网格，同样改为绿色。
- 旧配置里的蓝色默认值会自动迁移为绿色（只有仍是旧默认值时才改，自定义颜色不受影响）；`HudLinePixels` 默认 2.4。
- 诊断 dump 的 `hud visibility` 行改为打印 `paused/cinematic/map/hudCanvas/flightCanvas`。

## 1.3.0

- **移除**世界空间穹顶（`Dome.Mode`/`Radius`/`VerticalOffset`/`LineWidth`/`FillOpacity` 及相关 `LineRenderer`/URP 材质代码），
  只保留 HUD 无穷远投影；配置段从 `[Dome]` 改为 `[Overlay]`（`DrawOverlay`、`HudLinePixels`、`ShowTurretOutlines`、`ShowGrid`、`GridAzStep/ElStep`）。
- **改变**面板定位：`Panel.PanelX/PanelY`（1080p 像素）→ `Panel.PanelCenterX/PanelCenterY`（0…1 屏幕比例，**以面板中心**为基准）。
- **修复** `General.FollowGameHud` 在正常飞行时把整个叠加层隐藏：原来的判定包含了菜单 Canvas 状态，
  而它在飞行中可能仍为 enabled；现在只看 `GameplayUI.GameIsPaused`、`DynamicMap.mapMaximized` 和 HUD Canvas 是否被关闭。
- **修复**面板文字被截断（尤其中文）：面板宽高改为按测量到的文本自动计算，行高按字体实际行高，超宽行自动缩小字号。
- **修复**自动语言检测：同时参考 `CultureInfo.CurrentUICulture`（`zh-CN`），避免 Unity 在启动早期把
  `Application.systemLanguage` 报成非中文；日志会打印 `mode / systemLanguage / culture` 便于确认。
- 诊断 dump 增加 `hud visibility:` 一行，打印 `paused/map/hudCanvas/menuCanvas` 便于排查。

## 1.2.0

- **新增**：把 `Turret.firingCones` 并入包线。按游戏自己的 `FiringConeChecker` 语义处理：
  `exclusion=false` 只允许锥内、`exclusion=true` 挖掉禁区；锥面本身也画成边界弧。
  栅格、二维图、轮廓、HUD 投影全部经过同一条件（机械包线 ∩ 锥体约束）。
- **新增**：`General.FollowGameHud`（默认开）——暂停/设置界面、全屏地图、原生 HUD 关闭时，
  二维面板与 HUD 投影一起隐藏（之前设置界面里仍然可见）。
- **新增**：`General.PanelKey`（默认 `F6`）单独切换左下角二维面板，等价于改 `Panel.DrawPanel`。
- 诊断 dump 增加每座炮塔的 `cones=` 数量与每个锥的角度/轴/禁区内标志。

## 1.1.0

- **修复**：HUD 二维图的俯仰轴被垂直镜像（`Texture2D.SetPixels32` 是自下而上写入，而面板数据是自上而下），
  导致色带位置与"指向"标记对不上、看起来和实际可动范围不一致。
- **新增**：`Dome.Mode`，默认 `Hud` —— 把包线按方向投影到无穷远，像 HUD 俯仰刻度线一样只跟随机头姿态，
  没有位置视差；`World` 保留原来的机体周围穹顶，`Both` 同时显示。
- **新增**：`Dome.HudLinePixels` 控制 HUD 投影线宽。
- HUD 投影走屏幕空间 Canvas（自绘 mesh），因此不会出现在 MFD / 武器摄像头里，也不依赖渲染管线 shader。
- 投影/裁剪数学抽到 `GimbalDisplay.Core.HudProjector` 并加入单元测试（轴对齐、45°、相机旋转、跨相机平面裁剪）。

## 1.0.0

- 首个版本：读取 `Turret.traverseRange` / `minElevation` / `maxElevation`，显示当前武器站（或全车）炮塔的
  指向范围并集；世界空间线框穹顶 + 二维方位/俯仰图 + 目标是否在包线内；中英文界面；`F7` 开关、`F9` 诊断。
