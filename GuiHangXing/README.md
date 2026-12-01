# 桂航星 · 火箭发射模拟原型

这是个可直接用 Unity 打开的工程骨架。打开工程后，编辑器脚本会自动创建可玩原型场景。

**在线试玩（GitHub Pages）：** https://king001gg.github.io/GuiHangXing/

## 当前环境说明

生成这份工程的机器最初没有安装 Unity，因此无法直接进入 Play Mode。
当前机器已经安装 **Unity 2022.3.62f3c1**（Unity 中国版）和 Unity Hub，可以用
`Launch-GuiHangXing.bat` 或 Unity Hub 打开本目录。

## 环境要求

- Unity Hub
- Unity **2022.3.62f3c1**（当前已安装的版本）。其他 2022.3.x LTS 通常也可以，Hub 会提示版本升级。
- 如果目标是 WebGL：安装 Editor 时勾选 **WebGL Build Support**（当前安装已包含）。
- TextMeshPro 3.0.6 会由 `Packages/manifest.json` 自动解析。

## 游戏入口（主菜单）

WebGL 构建的启动场景是游戏入口 `Assets/Scenes/GuiHangXingEntry.unity`：

- **开始发射 · 第二关** → 进入第二关「发射入轨」（目标 70 km + 2000 m/s）；
- **原型任务 · 第一版四关卡** → 进入第一版原型（探空 / 卡门线 / 入轨 / 载荷）；
- **操作说明** → 打开键位说明弹层（Esc 关闭）。

快捷键：Enter / 空格 开始，P 原型任务，I 操作说明；第二关与原型场景内按 Esc 返回入口。
第二关和原型场景的 HUD 右上/顶部还各有一个常驻的 **“← 返回菜单”** 按钮
（`MenuBackButton`，运行时生成独立 Overlay Canvas），点击即可回到入口页。

构建顺序固定为：入口 → 第二关 → 原型。菜单 **Tools → GuiHangXing → Rebuild Entry Scene**
可重新生成入口场景；命令行入口为 `GuiHangXingEntrySceneBuilder.RebuildEntryFromCommandLine`。

## 启动步骤

1. 双击工程根目录的 `Launch-GuiHangXing.bat`。
   - 或者：Unity Hub → Projects → **Add project from disk** → 选择本目录。
   - 或者直接打开 `E:\APP\2022.3.62f3c1\Editor\Unity.exe` 并选择本工程。
2. 首次打开时等待包导入。
   - 场景会自动生成到 `Assets/Scenes/GuiHangXingPrototype.unity`。
   - 如果 Console 提示 TextMeshPro 基础资源正在导入，等待导入结束后会自动重试。
   - 如果场景没有自动生成，执行菜单 **Tools → GuiHangXing → Rebuild Playable Scene**。
3. 点击 Unity 顶部的 **Play**。

> 首次打开时，如果 Unity 提示无法识别工程（缺少 ProjectSettings 默认配置），
> 可以新建一个 3D（Built-in Render Pipeline）工程，然后把本目录下的
> `Assets` 复制进新工程；如果新工程没有 TextMeshPro，先在 Package Manager 中安装，
> 再执行上面的场景生成菜单。

## 操作

| 按键 / 界面 | 功能 |
| --- | --- |
| Enter | 按当前选择和组装配置开始倒计时 |
| A / ← | 手动向左压姿态，松手后保持当前角度 |
| D / → | 手动向右压姿态，松手后保持当前角度 |
| Space | 在 50 km 以上尝试级间分离 |
| 重力转弯: 自动 / 手动 | 飞行界面下方按钮，切换自动重力转弯和手动姿态 |
| 左转 / 右转 | 触屏压杆按钮，按住持续转向 |

飞行界面默认开启**重力转弯辅助**，会根据高度自动从竖直逐渐压向水平；
关闭后可用键盘或触屏手动控制。火箭会受简化气动阻力影响，低空速度不会无限增长。

## 组装与关卡

开始界面提供四个任务，并允许调整火箭方案：

- **探空火箭**：15 km 高度，无助推、60% 燃料即可完成；
- **跨卡门线**：100 km 高度，只看高度；
- **首次入轨**：100 km 高度 + 水平速度 7000 m/s；
- **载荷入轨**：把 2 t 载荷送入 120 km 轨道，水平速度 7200 m/s。

配置项：

- **助推器**：0 / 2 / 4 台，影响推力、燃料、起飞质量和视觉模型；
- **燃料装载**：60% / 80% / 100%，影响燃烧时间和推重比；
- **上面级**：标准 / 增强，增强上面级质量更大，但分离后推力更高。

界面实时显示推重比、起飞质量、燃料、燃烧时间，以及配置是否可起飞。

任务成功条件由关卡定义；探空和卡门线只要求高度，入轨类关卡还要求水平速度。
失败条件：推重比不足无法起飞、俯仰角超出动态安全走廊、燃料耗尽仍未达到目标。

## 星级与飞行复盘

- 基础成功获得 1 星；
- 剩余燃料 ≥ 10% 再获得 1 星；
- 用时不超过关卡参考时间再获得 1 星。

结算界面显示关卡成绩、用时、剩余燃料、最高点、最大水平速度和
**飞行遥测曲线**（高度 / 水平速度对时间），并将最佳星级保存到浏览器。
点击“返回组装”可以重新选择关卡和配置。

## 场景内容

编辑器脚本会自动生成：

- 完整的二级运载火箭：整流罩、芯一级、上面级、最多四台助推器、尾翼、发动机喷管、
  分离脱落动画、火焰与尾焰粒子
- 发射场：混凝土发射台、勤务塔、勤务臂、燃料储罐、探照灯、警示标记
- 程序化天空、方向光、高空星空、升空后自动隐藏发射场
- 组装界面、任务选择、目标进度条、动态安全走廊、屏幕压杆按钮、
  重力转弯辅助、一级分离按钮
- 成功 / 失败结算、星级、遥测曲线、返回组装
- 场景加入 Build Settings

## 游戏流程

1. 在组装界面选择任务，调整助推器、燃料和上面级；确认推重比与燃料。
2. 点击“开始倒计时”或按 Enter。
3. 倒计时结束后点火升空；HUD 显示高度、水平速度、垂直速度、推重比、俯仰角、
   动态安全走廊和燃料。
4. 50 km 后出现“一级分离”按钮，按空格或点击按钮分离。
5. 达到关卡目标后进入结算；探空/卡门线只看高度，入轨关卡还要求水平速度。
6. 结算界面可点击“返回组装”，重新选择任务或调整配置。

## 第二关：发射入轨（新增场景）

第二关是一个独立的发射关卡场景 `Assets/Scenes/GuiHangXingLevel2.unity`。
它从游戏入口（主菜单）的“开始发射”进入；第一版四任务原型保留为另一个场景，
可以从入口的“原型任务”进入。第二关结算界面的“返回菜单”会回到入口。

### 接入的核心模块

第二关把 `Assets/Scripts/Core/` 里的八个脚本全部接入：

- `KspPhysics`：物理核心（质量 / 推力 / 燃料 / 指数大气 / 平方阻力 / 二维积分 /
  齐奥尔科夫斯基 Δv / 分级质量）；
- `SASController`：PD 姿态稳定（TVC + 动量轮，带电池消耗）；
- `StagingManager`：分离组脱离、分离体独立下坠物理、发动机视觉切换；
- `TelemetryHUD`：左侧遥测 HUD（TMP_SetCharArray，零 GC 数字格式化）；
- `AerodynamicsSystem`：大气密度 / 动压 / 阻力与 Max Q 判定；
- `LaunchRocketController`：改为 KspPhysics 的适配层，保留第二关原接口并实现 Max Q 保护；
- `StagingSystem`：改为 StagingManager 的适配层，负责助推器 / 整流罩 / 芯一级分离流程；
- `LaunchLevelManager`：倒计时、遥测 struct 广播、成功 / 失败判定。

> 接入说明：KSP 核心与第二关两批脚本原本各自实现了一套飞行物理。
> 接入时以 `KspPhysics` 作为唯一的物理源，避免同一枚火箭被两套积分重复驱动；
> 第二关的 `LaunchRocketController` / `StagingSystem` 因此改为适配/流程层。

### 第二关操作

| 按键 / 界面 | 功能 |
| --- | --- |
| （倒计时结束） | 自动点火 |
| A / D 或 ← / → 或屏幕左/右压杆 | 压杆（按住时临时切到 SAS 手动，松开后锁定当前姿态） |
| W / S 或 ↑ / ↓ 或屏幕油门按钮 | 连续调节油门 |
| 1 / 2 / 3 / 0 | 油门预设：100% / 70% / 50% / 0% |
| Space 或“分离”按钮 | 分离：助推器 → 抛整流罩 → 抛芯一级 |
| T 或 SAS 按钮 | 切换 SAS 模式（手动 / 锁定姿态 / 顺行 / 逆行 / 地平线） |
| R 或结算“重试” | 重开关卡 |
| Esc | 返回游戏入口 |
| M | 地图视图（左侧遥测的轨迹预测） |

成功条件：高度 > 70 km 且水平速度 > 2000 m/s。失败条件：动压超限解体、
燃料耗尽后下坠、或撞地。

### 第二关构建

- 菜单 **Tools → GuiHangXing → Rebuild Level 2 Scene**：重新生成第二关场景；
- 菜单 **Tools → GuiHangXing → Build WebGL**：构建全部场景（入口为启动场景）。

命令行：

```text
Unity.exe -batchmode -quit -nographics -projectPath <工程目录> ^
  -executeMethod GuiHangXingLevel2SceneBuilder.RebuildLevel2FromCommandLine

Unity.exe -batchmode -quit -nographics -projectPath <工程目录> -buildTarget WebGL ^
  -executeMethod GuiHangXingWebGLBuilder.BuildFromCommandLine
```

本地预览（在工作区根目录启动 HTTP 服务）：

```text
node .run/server.mjs GuiHangXing/Builds/WebGL 8090
```

然后打开 `http://127.0.0.1:8090/`。

## 电影感改造 · P1（光影 / 后处理 / 镜头 / 音效 / UI 动效）

P1 在不改玩法的前提下，把整体观感从“原型”提升到“可展示”：

- **黄昏光照**：低角度暖色主光 + 冷色填充光 + 冷色轮廓光；暖色环境光与线性雾
- **自定义天空**：`Assets/Shaders/GuiHangXingDuskSky.shader`，三段渐变 + 太阳圆盘/光晕 + 地平线暖雾
- **自研后处理**：`Assets/Shaders/GuiHangXingPost.shader` + `CinematicPostFX.cs`，
  包含 Bloom、ACES 色调映射、冷暖色彩分级、饱和度/对比度、暗角、胶片颗粒；移动端自动降级
- **镜头反馈**：相机拆成 `Camera Rig`（跟随/漂移）+ `Camera`（`CameraFeedback` 抖动 / FOV 冲击）；
  点火、分离、抛罩、爆炸、失败都有不同强度的镜头反馈
- **程序化音效**：`GameAudio.cs` 运行时合成全部声音（无音频文件）——引擎循环轰鸣（随油门/高度变化）、
  点火、分离、抛罩、爆炸、倒计时提示音、UI 点击、成功/失败短旋律、高空风声；`V` 键静音
- **UI 动效**：入口标题/按钮编排入场（`EntryIntro`）、面板淡入上移（`UiEntrance`）、
  按钮悬停放大（`UiButtonHover`）、警告呼吸（`UiPulse`）、高度/速度读数平滑、进度条缓动
- **转场**：入口 ↔ 关卡黑场淡入淡出（`SceneTransition`）
- **尾焰增强**：`EngineFlameFX` 叠加面向相机的加法光晕、闪烁与发动机点光
- **渲染质量**：`RenderQualitySetup` 在运行时开启阴影/像素灯并限制预算，桌面端 60fps 目标

> 说明：P1 只做观感与反馈，玩法逻辑（KSP 物理、分级、MaxQ、关卡判定）未改动。
> WebGL 构建已关闭数据缓存（`PlayerSettings.WebGL.dataCaching = false`），
> 避免 2022.3 WebGL 偶发的场景缓存读取竞态。

## 电影感改造 · P2（电影化运镜 / HUD 重构 / 结算动画）

- **三镜头运镜**：`Level2CameraDirector.cs`
  - 倒计时：发射台低角度缓慢推近（简报面板移到右侧，不再挡住火箭）；
  - 点火：切到发动机特写 + 镜头抖动；
  - 跟踪：平滑拉远到侧后方跟拍，再交给 `PrototypeCameraFollow`；
  - 结算：围绕火箭缓慢环绕；
  - 点火特写期间按 A/D/W/S/空格可立即跳到跟踪镜头。
- **科技 HUD**（A 电影感为主 + 少量 B）：`Level2TechHUD.cs`
  - 左右两侧 **高度 / 速度刻度带**（7 行窗口、中间行高亮）；
  - 底部 **俯仰梯**（-30° ~ +90°，金色指针）；
  - 左下 **事件流日志**（点火、Max Q 超限/通过、重力转弯、分离、抛罩、成败）。
- **结算动画**：`Level2HUD` 数字逐项滚动；`Level2TelemetryChart.cs` 用 UI Graphic
  现场绘制飞行遥测曲线（高度 / 水平速度，含 70 km、2000 m/s 目标参考线）。
- **布局**：常驻“返回菜单”按钮移到右下角，避免与右侧信息面板/刻度带重叠。

> P2 仍然只改表现层；物理、Max Q 判定、分级与成功条件完全复用 P1 的逻辑。

## 电影感改造 · P3（材质细节 / 环境过渡 / 加载页 / 音效打磨）

- **程序化贴图**：`Assets/Editor/GuiHangXingProceduralTextures.cs` 在编辑器内生成
  `Assets/Textures/SootNoise.asset`、`RocketPlaque.asset`、`CloudNoise.asset`（噪声 / 5×7 位图铭牌 / 云层 alpha），不引入外部图片。
- **箭体细节**：一级箭体底部熏黑环、四条垂直流痕、正反两面 **GHX-01 铭牌**（`RocketBuilder.AddWeathering`）。
- **热浪**：后处理新增 `_HeatHaze`，随油门与低空平滑增强；只作用画面下半部，避免整屏抖动。
- **云层**：8 km 高度三层云板（按 0.001 的世界缩放正确摆放）+ 穿云白闪 overlay；
  云层在 3.5–13.5 km 之间显示，overlay 在 8 km ±2.5 km 淡入淡出。
- **天空 / 星空过渡**：天空盒颜色、雾、环境光随高度插值到近太空；16 km 起星空粒子开始播放，
  30 km 后隐藏发射场（`Level2EnvironmentController`）。
- **加载页**：重做 WebGL 模板加载界面（暗场遮罩 + 任务编号 + 轮播任务提示 + 进度条 + 淡出），
  并遮掉默认 Splash 背景。
- **任务简报**：右侧简报面板补充“高度 70 km / 水平速度 2000 m/s / 安全通过 Max Q”目标清单。
- **音效打磨**：新增 Max Q 低频轰鸣、分级撞击声，与热浪、镜头抖动协同。

## UI 重设计（U1 已完成）

按已确认的效果图方案，入口页与 WebGL 加载页已重做：

- **设计系统**：`Assets/Editor/GuiHangXingUiTheme.cs` 统一色板（深空黑 / 暖金 / 冰青 / 警示色）与线宽、透明度。
- **入口页**：
  - 上下电影黑边 + 四角取景框；
  - 左侧渐变压暗，右侧保留 3D 火箭；
  - 超大细字标题 + 金色发丝线 + 英文全大写字距；
  - 菜单改为 `01/02/03` 编号行，默认高亮第一项，悬停时金色细线、箭头、任务说明淡入（`UiMenuRow`）；
  - 底部版本/分辨率元数据、右下发射场注释、右上任务编号；
  - 操作说明弹层改成细线边框 + 幽灵关闭按钮。
- **加载页**：WebGL 模板重做——eyebrow、字标、任务编号、1px 进度线 + 菱形游标、系统检查轮播、底部 build 信息、淡出进入主菜单。
- **验证**：入口 → 第二关 → Esc 返回入口链路正常（第二关 HUD 仍为旧版，U2 重做）。

> U2（第二关 HUD 重构 + 文字动效）、U3（结算复盘页 + 原型页统一）待继续。

## UI 重设计（U2 已完成）

- **新版飞行 HUD**（`Level2DashboardHUD`）：
  - 左上「ALTITUDE · KM」+ 超大高度读数（`UiNumberRoller` 数字滚轮）+ 细线微表格（速度 / T+ / 油门 / 分级 / DV / 电池）；
  - 右上状态列（MAX Q / 油门 / 分级 / SAS / 重力转弯），细线分隔、无卡片；
  - 顶部 lower-third 任务标识 + 时钟 + 琥珀色 Max Q 警告条（呼吸）。
- **旧遥测/目标/信息面板隐藏**，由新版仪表取代；旧 warning/hint 断开引用，避免重复。
- **刻度带 / 俯仰条 / 事件时间轴**改为透明细线风格；倒计时阶段自动隐藏，进入上升段再出现。
- **控制栏**改为描边幽灵按钮 + 键位小字（保留触屏按住逻辑）。
- **文字动效**：
  - `UiSpacingPulse`：倒计时每秒字距脉冲；
  - `UiTypewriter`：任务简报逐字显示；
  - `UiNumberRoller`：高度数字滚轮；
  - 事件流新行淡入 + 轻微放大。
- **验证**：入口 → 第二关 → 倒计时 → 上升段 HUD 链路正常（WebGL 重建 0 errors），截图见 `design/ui-realized-u2-*.png`。

> U3（结算复盘页 + 原型页统一 + 打磨）待继续。

## UI 重设计（U3 已完成）

- **结算复盘页**：全屏编辑式布局——左侧 `FAILURE / SUCCESS` 大字 + 中文结论 + 原因，右侧细线遥测曲线，
  下方四列数字（用时 / 最高高度 / 最大速度 / 峰值动压，含单位），底部文字型操作（重新发射 / 返回菜单），
  右下角朱砂印章（「入轨」/「未达」）。
- **数字滚动**：结算数字从 0 逐项滚动到最终值；曲线从左向右绘制。
- **返回菜单按钮**：改为描边幽灵样式（透明底 + 细线边框 + 浅色文字），与新版 UI 统一。
- **原型页统一**：配色、按钮、强调线统一到新设计系统（幽灵按钮 + 细线），原有四关卡玩法布局保持不变。
- **曲线修正**：失败任务也能看到曲线细节（按数据自适应缩放），目标参考线只在对应比例内绘制。
- **验证**：入口 → 第二关 → 结算 → Esc 返回入口 → P 原型 链路正常（WebGL 重建 0 errors）；
  截图见 `design/ui-realized-u3-result.png`、`design/ui-realized-u3-prototype.png`。

> 至此 U1/U2/U3 三阶段 UI 重设计完成；后续又做了一轮标签对比度提亮与数字滚轮遮罩修正。

## 原型页编辑式排版 + 开源字体

- **原型组装页**改为入口页同款编辑式排版：左侧超大标题/编号任务列表（细线 + 金色选中态），右侧车辆配置与发射操作，上下电影黑边 + 渐变压暗；场景背景可透出。
- **开源字体**：引入 OFL 字体 Barlow Condensed（英文标题/标签）与 JetBrains Mono（数字/键位），中文继续 Noto Sans SC；
  字体资产由 `GuiHangXingExternalFontBuilder` 在编辑器生成，入口/第二关/结算/原型按英文/数字自动应用。
- 验证：入口、第二关、原型链路正常；WebGL 构建 38.7 MB、0 errors。

## 当前实现范围

这一版已完整实现“准 KSP”的发射玩法闭环：

- 2.5D 飞行：俯仰改变推力方向，水平速度决定能否入轨；
- 简化气动阻力和动态安全走廊；
- 自动/手动重力转弯辅助；
- 0 / 2 / 4 台助推器、60 / 80 / 100% 燃料、标准/增强上面级；
- 四个关卡：探空火箭、跨卡门线、首次入轨、载荷入轨；
- 星级评价、最佳星级持久化、飞行遥测曲线复盘。

后续可继续加入更真实的推力分级、发动机节流、风场与更多任务。

## HUD 语言

HUD 和任务界面使用中文，依赖工程内的 Noto Sans SC TMP 字体资产
`Assets/Fonts/NotoSansSC SDF.asset`。字体由 `GuiHangXingFontBuilder` 生成，
TextMeshPro 会在运行时动态补齐缺少的字形。

## WebGL 发布

1. File → Build Settings → **WebGL** → Switch Platform。
2. 确认 `Assets/Scenes/GuiHangXingPrototype.unity` 已在 Scenes In Build 中。
3. Build（或 Build And Run）。

也可以直接用菜单 **Tools → GuiHangXing → Build WebGL** 或命令行构建：

```text
Unity.exe -batchmode -quit -projectPath <工程目录> -buildTarget WebGL ^
  -executeMethod GuiHangXingWebGLBuilder.BuildFromCommandLine
```

构建输出目录：`Builds/WebGL/`。当前原型构建为了本地直接预览，关闭了 WebGL 压缩；
正式部署时建议开启 Brotli/Gzip，并让 Web 服务器返回正确的 `Content-Encoding` 响应头。

本地预览需要 HTTP 服务器，不能直接双击 `index.html`。例如：

```text
python -m http.server 8090 --directory Builds/WebGL
```

然后打开 `http://127.0.0.1:8090/`。

## WebGL 性能约束

- 无 Rigidbody，无物理引擎，Transform 直接位移/旋转；
- 运行时 Update 不产生字符串或托管对象；
- HUD 每 0.1 秒才刷新一次，且只有显示值变化时才更新 TextMeshPro；
- 粒子/尾焰/分离烟雾全部预留为空方法，后续接对象池，不在运行时 Instantiate/Destroy。
