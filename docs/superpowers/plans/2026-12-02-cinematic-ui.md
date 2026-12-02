# Cinematic Aerospace UI Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 将用户选定的 B「电影航天」参考图落实到桂航星游戏，修复中文超细字重，并统一入口、简报、飞行、结算、原型与加载界面。

**Architecture:** 沿用现有 Unity UGUI/TMP 场景生成器与运行期控制器，集中定义字体角色和主题颜色，在各 builder 中调整布局。先建立字体基础，再独立修改三个场景与加载模板，最后串行重建并验证完整 WebGL。现有工作区作为基线，不创建丢失脏改动的干净工作树。

**Tech Stack:** Unity 2022.3.62f3c1、C#、UGUI、TextMeshPro 3.0.6、Python 3.12/fontTools 4.65.0、HTML/CSS、Playwright CLI。

**Spec:** `docs/superpowers/specs/2026-12-02-cinematic-ui-design.md`

## Global Constraints

- 不更改飞行物理、关卡判定、任务数据、按键绑定、相机行为或场景路由。
- 对已序列化的 Unity 场景和已修改的生成脚本做增量修改，保留当前工作区已有改动。
- 更新构建产物时由场景 builder 与 WebGL 构建流程生成，避免手工编辑打包资源。
- 英文/数字字体只按明确的文本角色应用，不能因名称包含 `Title` 或 `Label` 而误替换中文字体。
- 1920×1080 下中文笔画清楚、主按钮一眼可辨、关键文字与场景物体有稳定对比度；较窄窗口下内容不重叠且可读。
- 保留入口、简报、倒计时、飞行、成功/失败结算、返回入口、原型任务和 WebGL 加载流程。

## Review Focus

1. **中文与混排动态文本：** 空字符串稍后更新为中文、SAS 状态、失败原因、标点和数字单位仍有正确字形。由 Task 1 的字体验证与 Task 3 的运行期检查覆盖。
2. **视口和文字长度：** 1920×1080 与 1280×800，以及最长失败原因/任务标题，不遮挡操作或火箭。由 Tasks 2–4 的截图检查覆盖。
3. **生命周期与重复入口：** 结算重试/返回后不重复创建 HUD、返回按钮或事件监听。由 Task 3 和 Task 6 的重复流程检查覆盖。
4. **高亮与输入：** hover、focus、禁用状态以及键盘/触屏仍可辨认和操作；UI 不截断飞行按住输入。由 Tasks 2–4 的交互检查覆盖。
5. **构建与重新导入：** TMP 子资产/引用持久，首次加载和页面刷新均可用，构建场景固定为 Entry→Level2→Prototype。由 Task 1 的重载验证与 Task 6 的构建检查覆盖。

## 文件边界与执行约定

- 路径以仓库根目录为基准；以下简写为 `Assets/` 的路径均相对于 Unity 项目目录 `GuiHangXing/`。
- 字体：修改 `GuiHangXing/Assets/Editor/GuiHangXingFontBuilder.cs`、`GuiHangXingExternalFontBuilder.cs`；新增 `GuiHangXingUiTypography.cs`、`GuiHangXingUiValidation.cs` 和 `tools/build_ui_fonts.py`。
- 视觉：修改 `GuiHangXing/Assets/Editor/GuiHangXingUiTheme.cs` 与 Entry/Level2/UI 三个 builder；只有删除重复 UI 或适配布局必要时才修改运行期 HUD、`MenuBackButton` 和文字阴影工具。
- 资源：新增 Regular/SemiBold 中文静态源与 TMP 资产；保留现有 VF 和旧 TMP 文件及其 GUID，不删除重建旧资产。
- 模板：修改 `GuiHangXing/Assets/WebGLTemplates/GuiHangXing/index.html`；`Builds/WebGL` 最终仅由 builder 更新。
- 验证：现有 `GuiHangXingValidation` 仅包含旧桩文件与 DLL，不能当作本次编译/测试成功证据。不为静态颜色/布局写镜像实现的测试；新增验证器只检查字体、场景引用与可交互结构。
- 开始写代码前，将 `Assets`、`ProjectSettings`、`Packages`、已跟踪的 `Builds/WebGL`、`design` 和当前 git 状态/差异保存到项目外的带时间戳备份。禁止 reset/checkout/stash 丢弃基线；不整文件提交混有先前工作内容的改动。
- 参考图：复制已获选择的 `C:/Users/MECHREVO/.codex/visualizations/2026/12/02/01a2370d-1397-7a61-84ae-a5642a73b2e5/ghx-ui-abc/B-cinematic.png` 到 `design/cinematic-b-reference.png`。

### Task 1: 中文字体、角色分配与共享色板

**Files:** `tools/build_ui_fonts.py`；`GuiHangXing/Assets/Editor/{GuiHangXingFontBuilder,GuiHangXingExternalFontBuilder,GuiHangXingUiTypography,GuiHangXingUiValidation,GuiHangXingUiTheme}.cs`；`GuiHangXing/Assets/Fonts/`。

**Interfaces:** 保留 `BuildFontAsset(): TMP_FontAsset` 和 `BuildFromCommandLine(): void`。新增 `EnsureFonts(out TMP_FontAsset regular, out TMP_FontAsset semibold): void`；新增 `GuiHangXingUiTextRole { Body, Heading, Numeric, Caption, Keycap }` 与 `GuiHangXingUiTypography.Apply(TMP_Text text, GuiHangXingUiTextRole role): void`。新增 `GuiHangXingUiValidation.ValidateFontsFromCommandLine(): void`。

- [ ] **Step 1 — 保存基线并记录缺陷：** 备份后记录旧 TMP 的 `m_StyleName: Thin`、当前字体生成器会删除资产、三个 builder 最终全量覆盖字体的位置。确认本机 Unity 未占用此项目。
- [ ] **Step 2 — 生成真实字重：** `build_ui_fonts.py` 用 fontTools 从项目内 `NotoSansSC-VF.ttf` 实例化 wght=400/600，分别输出 `Assets/Fonts/NotoSansSC-Regular.ttf` 与 `NotoSansSC-SemiBold.ttf`；确认输出无 `fvar` 且 `OS/2.usWeightClass` 分别为 400/600，保留字体许可记录。
- [ ] **Step 3 — 建立 TMP 与字体角色：** 新资产为 `NotoSansSC Regular SDF.asset` 和 `NotoSansSC SemiBold SDF.asset`，使用动态图集并持久化子资产；`FontAssetPath` 改指向 Regular 新资产。Body/Caption 用 Regular，Heading 用 SemiBold，Numeric/Keycap 用 JetBrains Mono。数字字体缺字回退 Regular，不形成循环；空文本也按角色赋字体，移除宽泛名称猜测。最终全量字体覆盖改成只补空引用，不再覆盖已设角色。
- [ ] **Step 4 — 定义电影色板：** 背景 `#0D1216`、暖白 `#F3EFE5`、正文次级 `#D1D0C8`、弱标签 `#A7AEA9`、柔金 `#D7B77A`；保留红/绿语义色，冰青只用于需要区分的遥测曲线。缩小 `UiTextShadowUtility` 的范围，不再给所有小字加粗重阴影。
- [ ] **Step 5 — 验证：** `py tools/build_ui_fonts.py` 成功；Unity 先运行字体生成入口，再在独立进程运行 `ValidateFontsFromCommandLine`，要求两字体非 Thin、所需中文与 `0123456789 −→←Δv°%` 有字形、资产重载后引用与材质均有效，失败以非零退出。完成字体和辅助文件的增量审查。

### Task 2: B 方案入口与操作说明

**Files:** `GuiHangXing/Assets/Editor/GuiHangXingEntrySceneBuilder.cs`；仅必要时 `Assets/Scripts/UI/UiMenuRow.cs`；生成 `Assets/Scenes/GuiHangXingEntry.unity`。

**Interfaces:** 保留 `RebuildEntryFromCommandLine(): void`、`UiRefs` 的四个 Button/说明面板引用与 `EntryMenuController` 绑定；使用 Task 1 的字体角色和主题。

- [ ] **Step 1 — 建立 B 入口：** 1920×1080 参考排版：横向安全边距约 100 px，左侧正文区宽 570 px，标题约 128–140 px SemiBold；全屏 3D 背景上使用左暗右亮渐变与上下窄电影边。以 B 图为准，保留原相机位置/行为并用 UI 留白避让火箭。
- [ ] **Step 2 — 调整操作层级：** 主操作「开始发射」约 36 px，单独宽行、暖白标题、柔金选中线、箭头和 Enter；下方「原型任务」「操作说明」为次级。右下简洁显示 70 km/2000 m/s。保留开始、P、I、Esc 绑定和进入动画，不增加装饰性假数据。
- [ ] **Step 3 — 处理说明弹层：** 暖深色高不透明背景，Regular 正文与 SemiBold 小标题；沿用关闭按钮和 Esc。按 B 风格实现 hover/focus/pressed/disabled，选中不能仅依赖颜色。
- [ ] **Step 4 — 验证：** 重建 Entry 成功、Button 引用无空值；最终 WebGL 在两种视口截图核对，再测试开始/说明打开关闭/原型入口的鼠标与对应快捷键。主操作和火箭不互相遮挡。

### Task 3: 第二关简报、飞行与结算

**Files:** `GuiHangXing/Assets/Editor/GuiHangXingLevel2SceneBuilder.cs`；`Assets/Scripts/Level2/{Level2HUD,Level2DashboardHUD,Level2TechHUD,Level2TelemetryChart}.cs`；必要时 `Assets/Scripts/Menu/MenuBackButton.cs`；生成 `Assets/Scenes/GuiHangXingLevel2.unity`。

**Interfaces:** 保留 `RebuildLevel2FromCommandLine(): void`、`BuildUi(TMP_FontAsset font, Level2InputController inputController): UiRefs`、所有现有序列化输入/物理引用及运行期事件订阅。

- [ ] **Step 1 — 简报：** 右侧面板约 720 px 宽、深炭灰 alpha≥0.96，保留 70 km、2000 m/s、Max Q 规则、Δv/TWR、清单与键位；字体角色明确，中文正文约 20–24 px，减少大段重复说明。倒计时仍按现有流程自动进行，不添加阻断倒计时的新按钮。
- [ ] **Step 2 — 飞行 HUD：** 延续现有 `BuildFlightHud`/`BuildTechUi` 与数字滚轮，左侧突出高度/速度，右侧精简系统状态，下方保留转向/油门/SAS/分级控制；按暖白/柔金/危险红重设层级，保留中央火箭视野。删除重复显示层而非重写遥测计算。
- [ ] **Step 3 — 结算：** 暖深色稳定信息区，左侧结果/原因/操作、右侧曲线与四项数据；保留重试和返回。原因只显示一次；结算时隐藏常驻返回菜单覆盖层，恢复飞行/简报时仍可使用。成功/失败均明确文字标注，曲线保持两色区分。
- [ ] **Step 4 — 验证：** 重建 Level2 成功；最终构建中检查简报→倒计时→飞行→失败结算→R 重试→返回入口两轮无重复 UI，检查中文状态/长失败原因/滚轮数字不缺字或截断。核对 A/D、W/S、T、Space 和屏幕按住控制仍正确；成功状态可在仅编辑器的验证场景副本注入显示数据检查，不放宽生产判定。

### Task 4: 原型四任务与组装界面

**Files:** `GuiHangXing/Assets/Editor/GuiHangXingUIBuilder.cs`；仅必要时 `Assets/Editor/GuiHangXingSceneBuilder.cs`；生成 `Assets/Scenes/GuiHangXingPrototype.unity`。

**Interfaces:** 保留 `GuiHangXingUIBuilder.Build(TMP_FontAsset font, RocketController rocket, GameManager gameManager, PrototypeInput prototypeInput): GuiHangXingUIBuilder.Result`、`GuiHangXingSceneBuilder.RebuildFromCommandLine(): void`、`MissionUIController` 按钮与字段绑定。

- [ ] **Step 1 — 统一排版：** 任务列表与配置区沿用现有结构，应用真实中文字重、暖白/柔金层级和稳定渐变；缩小过大的标题/字距，为长任务名和配置说明留足区域。
- [ ] **Step 2 — 统一操作和结果：** 发射是唯一主操作，助推/燃料/上面级为次级操作；沿用星级、最佳记录、目标、配置统计、不可发射原因和遥测结果，不移除功能。
- [ ] **Step 3 — 验证：** 重建 Prototype 成功；最终构建中切换四任务与三类配置，检查选中/不可用状态、长标签和即时统计，执行一次倒计时/结果/返回组装，并以两种视口截图检查。

### Task 5: WebGL 加载页

**Files:** `GuiHangXing/Assets/WebGLTemplates/GuiHangXing/index.html`。

**Interfaces:** 保留 Unity loader、加载进度回调、错误提示、提示轮播、淡出和全屏入口；保留当前缓存策略。

- [ ] **Step 1 — 加载视觉：** 采用深炭灰、暖白标题与柔金进度线；中文使用 400/600 字重，去掉超细 300 和过宽字距。使用系统中文回退以确保字体加载前也可读，不新增联网字体依赖。
- [ ] **Step 2 — 验证：** WebGL 首次加载与刷新中进度/错误提示可见，不与背景混淆；窄视口下标题、进度和全屏按钮不重叠，无新增网络依赖。

### Task 6: 串行重建、场景验证与浏览器验收

**Files:** `GuiHangXing/Assets/Editor/GuiHangXingUiValidation.cs`；生成的三个 Scene 与字体子资产/`.meta`；`GuiHangXing/Builds/WebGL/`；`design/cinematic-b-*.png`；`GuiHangXing/README.md`。

**Interfaces:** 新增 `GuiHangXingUiValidation.ValidateScenesFromCommandLine(): void`，只读取构建场景验证，不保存场景。沿用 `GuiHangXingWebGLBuilder.BuildFromCommandLine(): void` 与 `.run/server.mjs`。

- [ ] **Step 1 — 串行导入并重建：** 使用下列命令模板，依次运行字体、Entry、Level2、Prototype、字体验证、场景验证。每个进程完成且退出码为 0 后再启动下一个；场景验证要求必要 Button/控制器引用存在，当前字体均非空、非 Thin，BuildSettings 顺序正确。

```powershell
& 'E:\APP\2022.3.62f3c1\Editor\Unity.exe' -batchmode -quit -nographics -projectPath 'E:\deepseek\GuiHangXingFight\GuiHangXing' -executeMethod <入口> -logFile 'E:\deepseek\GuiHangXingFight\design\<步骤>.log'
```

入口顺序：`GuiHangXingFontBuilder.BuildFromCommandLine` → `GuiHangXingEntrySceneBuilder.RebuildEntryFromCommandLine` → `GuiHangXingLevel2SceneBuilder.RebuildLevel2FromCommandLine` → `GuiHangXingSceneBuilder.RebuildFromCommandLine` → `GuiHangXingUiValidation.ValidateFontsFromCommandLine` → `GuiHangXingUiValidation.ValidateScenesFromCommandLine`。

- [ ] **Step 2 — 完整构建：** 确认已备份旧 `Builds/WebGL` 且无 `GHX_BUILD_SCENES` 覆盖后，以模板增加 `-buildTarget WebGL`，入口使用 `GuiHangXingWebGLBuilder.BuildFromCommandLine`。要求退出 0、BuildReport 成功、Entry→Level2→Prototype 三场景均包含、无编译错误；不得将旧 DLL 当作成功证据。
- [ ] **Step 3 — 浏览器流程：** `node .run/server.mjs GuiHangXing/Builds/WebGL 8090`；按前述 Tasks 2–5 在 1920×1080/1280×800 验证，保存入口、说明、简报、飞行、结算、原型和加载截图到 `design/cinematic-b-*.png`。浏览器 Console 无新增未处理异常或丢失资源；重试/返回流程至少两轮。
- [ ] **Step 4 — 交付审查：** 逐张查看截图、对照 B 参考图修正真实渲染差异，更新 README 的本次改造和实际验证记录；比较基线确认物理、场景路由、相机与无关 VFX/材质未被回退。只对本次新增且可明确分离的文件作提交，其余混合改动保留待用户审阅。报告已验证范围与尚未验证项目，不宣称未运行的测试通过。
