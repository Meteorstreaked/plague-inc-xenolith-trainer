# PlagueTrainer — 瘟疫公司：物竞天择 1.24.0.9 修改器

面向 **Plague Inc: Evolved 1.24.0.9（异星晶 / Xenolith）** 的单机修改器。.NET 10 / WPF，浅色玻璃拟态界面，单文件、无第三方控件库、无网络通信。

[![release](https://img.shields.io/badge/release-v1.0.2-6c5ce7)](../../releases/latest)

![overview](docs/screenshots/01-overview.png)

> 非官方项目，与 Ndemic Creations 无关。仅供离线单人游戏使用；请勿用于联机。仓库不包含游戏本体、反编译游戏代码或旧修改器资源。仅支持 **1.24.0.9**。

## v1.0.2 更新

- **冷进程主菜单 / 病原体选择界面直接解锁**：若解锁 getter 还没被游戏 JIT，修改器自动通过 Mono 运行时在游戏里调用 `mono_compile_method` 编译 9 个相关方法（日志 `MonoJitWake: compiled=9 missing=0`），然后再 AOB 扫描并打补丁。**不用先进对局**。
- **菜单秒连**：优先用 Mono 静态字段 `CGameManager.localPlayerInfo` → `CPlayerInfoSteam.disease`。菜单态直接连接（实测 0.09–0.11 秒），对局中直接绑定（0.2 秒）；菜单里 `localPlayerInfo` 为 null 时每 2 秒轮询，不再反复触发 14 秒全量扫描。地址缓存仍保留作后备。
- 实测全新重启的 PID 49408（位于 SELECT A PLAGUE TYPE 界面）：connect 0.11 秒；Enable Diseases 4 处补丁 0.16 秒、Scenarios 1 处、Genes 2 处；Disable 全部恢复原版；整段 0.5 秒。
- v1.0.1 的图标 / 60fps / 音效 / 直角窗口改动全部保留。

## v1.0.1 更新

- **新应用图标**：紫蓝渐变玻璃底 + 白色切面水晶 + 星芒（`Assets/AppIcon.ico`，多尺寸嵌入 exe / 任务栏 / 窗口 / 侧栏）。
- **60fps 优化**：五个页面改为常驻实例、只切换 `Visibility`；卡片阴影改用 `RenderingBias=Performance`；窗口改为全不透明直角非分层窗口，并移除窗口外圈光晕与 20px 阴影留白。`--perf` 实测切页约 **28.6 → 59.7fps**、滑块拖动 95 → 133fps、数字滚动 69 → 91fps（详见 [docs/VERIFICATION.md](docs/VERIFICATION.md)）。
- **提示音精简**：左侧导航、普通数值应用和连接状态变化静音；只在启用 / 禁用功能（锁定 / 解锁开关、解除全部锁定、一键解锁 / 还原）时播放提示音。设置页的“试听”按钮仍可按当前音量试音。
- 窗口外框现在是满幅直角，没有四角透明楔形残留。

完整变更历史见 [CHANGELOG.md](CHANGELOG.md)。

## 下载 / Download

- 到 [Releases](../../releases/latest) 下载 `PlagueTrainer.exe`（Windows x64，自包含，无需安装 .NET 或其它依赖）。
- 源码构建：需要 .NET 10 SDK。

```powershell
dotnet build .\src\PlagueTrainer\PlagueTrainer.csproj -c Release
# 发布单文件（与 Release 资产一致）
dotnet publish .\src\PlagueTrainer\PlagueTrainer.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:DebugType=None -p:DebugSymbols=false -o dist
```

## 它做什么

原版 8 项（来自 v1.18 风灵月影修改器的功能设计，**仅参考功能，不包含其代码或资源**）：

| 功能 | 说明 |
|---|---|
| DNA / 进化点数 | 写入当前可支配进化点；异星晶模式下同一个数就是 XNA 点数 |
| 传染性 / 严重性 / 致死性 | 同时写基础值与 `*Max`，界面条与效果一致 |
| 解药进度 | 0–100%；同步写 `globalCureResearch = 进度 × cureRequirements`，不会被下一回合重算抹掉 |
| 解锁全部病原体 | 解锁普通与解药模式的病原体 |
| 解锁全部官方场景 | 解锁全部官方场景选择 |
| 解锁全部基因 / 任务部队 | 解锁基因与任务部队配置 |

异星晶新增：

- **XNA 点数**（`evoPoints`）
- **调查进度** `xenolithInvestigating`
- **研究阶段** `xenolithResearchStage`（0 调查 / 1 研究 / 2 部署 / 3 完成）
- **扰乱部署** `xenolithDeployment`
- **异星化进度** `crystalTerrainWeightedAvg`
- **解药进度** 在异星晶的“研究”阶段即 `cureCompletePercent`，可任意设置并锁定

所有数值卡都支持输入、滑块、应用、快捷按钮和**锁定**（约每 500 ms 回写）。

## 使用

1. 先启动游戏。可以在主菜单 / 单人游戏准备界面 / 基因选择界面，也可以在对局中。
2. 打开 `PlagueTrainer.exe`。
   - **在菜单/准备界面也可以连接**：显示“等待进入对局 · 解锁可用”。此时“解锁”页的三项可以直接开——先把想玩的病原体/场景/基因解锁，再进游戏即可。
   - 数值类修改要等进入一局游戏后才会生效；进入对局后会自动绑定。
3. **快速连接（v1.0.2）**：优先用 Mono API 读 `CGameManager.localPlayerInfo` —— 主菜单 / 病原体选择界面实测 **0.09–0.11 秒**连接，对局中由 `localPlayerInfo.disease` 直接定位（实测 **0.2 秒**）。只有 Mono 快通道不可用时才回退到只读内存扫描（约 14 秒，界面不会卡住）。地址缓存仍写 `%LOCALAPPDATA%\PlagueTrainer\address-cache.txt` 作为后备。
4. 若解锁时 getter 尚未 JIT：v1.0.2 会自动用 Mono 编译后再试，**不需要先进入对局**；若仍提示未找到，再点开对应列表（主游戏病原体选择 / 官方场景）后重试。
5. 关闭修改器窗口：停止 500ms 计时器、注销全部全局热键、恢复所有解锁补丁原字节、关闭进程句柄，进程退出。

> v1.0.2 一般新游戏进程也是秒连；只有 Mono 快通道不可用时才会回退到约 14 秒对象扫描（并配合地址缓存）。

### 全局热键

热键在游戏窗口前台时也生效（`RegisterHotKey`，退出时注销）。

| 热键 | 动作 |
|---|---|
| Numpad 1 | DNA/XNA 设为 9999（异星晶写 XNA） |
| Numpad 2 | 传染性设为 100 |
| Numpad 3 | 严重性设为 100 |
| Numpad 4 | 致死性设为 0 |
| Numpad 5 | 解药进度清零 |
| Numpad 6 | 解锁全部病原体 |
| Numpad 7 | 解锁全部官方场景 |
| Numpad 8 | 解锁全部基因 / 任务部队 |
| Ctrl+1 … Ctrl+5 | 总览 / 常规修改 / 异星体 / 解锁 / 设置 |
| Ctrl+Shift+U | 一键解锁全部三项 |
| Ctrl+Shift+R | 解药进度清零 |
| Ctrl+Shift+X | 解除所有数值锁定 |

## 截图

界面预览由 WPF `RenderTargetBitmap` 生成（2480×1560，2× DPI）；图例使用 Sample 演示数据以展示完整状态。连接真实游戏后的验证记录与数据见 [docs/VERIFICATION.md](docs/VERIFICATION.md)。

| 总览 | 常规修改 |
|---|---|
| ![overview](docs/screenshots/01-overview.png) | ![general](docs/screenshots/02-general.png) |
| **异星体** | **解锁** |
| ![alien](docs/screenshots/03-alien.png) | ![unlock](docs/screenshots/04-unlock.png) |

## 结构

```
src/PlagueTrainer/
  Memory/      进程读写、常驻页扫描、TrainerLocator、UnlockManager（AOB/RWX 补丁）
  Services/    RealTrainerBackend（ITrainerBackend 真实实现）、全局热键、提示音
  ViewModels/  MVVM 页面模型：总览 / 常规 / 异星体 / 解锁 / 设置
  Views/       WPF XAML 页面 + 自写玻璃拟态控件模板
  Controls/    AnimatedNumber、IconGeometries、PageKeyVisibilityConverter
  Assets/      Inter / Geist Mono / HarmonyOS Sans SC 字体；合成提示音；AppIcon.ico/png
  Models/      TrainerSnapshot / 命令 / 字段元数据
  Runtime/     --capture / --selftest / --perf 离屏截图与帧率基准
docs/          技术文档、验证记录、截图
licenses/      第三方字体许可（OFL / HarmonyOS Sans Fonts License Agreement）
```

### 实现要点

- **定位**：扫描 `SPDisease` 类型名 → MonoClass → vtable/实例候选 → 用 `SPDisease.diseaseData`（+0x7a8）与异星体字段范围过滤 → 用 `CPlayerInfoSteam.disease`（+0x20）确认当前活跃对象；不接受“像疾病数据”的残留旧对象。
- **菜单态**：没有活跃 `disease` 时仍附着进程并允许解锁；数值命令会明确提示需要进入对局。`CPlayerInfoSteam.disease` 变化后自动切换/绑定当前对局。
- **Mono 快通道**：`CGameManager.localPlayerInfo` 静态字段 → `CPlayerInfoSteam.disease`；`mono_compile_method` 可在冷进程自动 JIT 解锁 getter（`MonoJitWake.cs`，用游戏自带 Mono 导出，DLL SHA 校验）。
- **旧解析链仍保留**：`SPDisease` 类型名 → MonoClass → vtable → 候选 → `CPlayerInfoSteam.disease` 确认；`address-cache.txt` 缓存 pid/StartTime/指针作为 fallback。
- **解锁**：对 4 个已 JIT 的 getter 做 AOB 通配扫描（`GetDiseaseUnlocked` / `GetCureUnlocked` / `GetGeneUnlocked` / `HasUnlockedScenario` 及同构 MP getter），入口写 `31 C0 B0 01 C3`（`mov al,1; ret`），关闭开关或退出时逐字节恢复。AOB 扫描全部 executable private 内存，不依赖工作集常驻页。不修改存档文件。
- **写值**：全部绝对地址都在运行时解析，无写死指针；只持有单个游戏进程句柄。
- **性能**：页面实例常驻、仅切换 Visibility；窗口全不透明（`AllowsTransparency=False`）避免分层窗口开销；`--perf` 用 `CompositionTarget.Rendering` 量帧间隔。详见 [docs/TECHNICAL.md](docs/TECHNICAL.md) 的性能一节。
- **开销**：无安装器、无驱动程序、无 Windows 服务、无子进程、无网络请求、无托盘常驻；设置存于 `%LOCALAPPDATA%\PlagueTrainer\settings.json`。

详见 [docs/TECHNICAL.md](docs/TECHNICAL.md) 与 [docs/VERIFICATION.md](docs/VERIFICATION.md)。

## 已知边界

- **只支持 Plague Inc: Evolved 1.24.0.9 / Unity 6000.3.28f1 / x64 Mono / Windows x64**；游戏更新后偏移与 AOB 可能失效。
- 只用于离线单人游戏。使用前请自行确认所在地区的法律与游戏 EULA；造成的一切后果自负。
- 异星化进度与解药进度会被游戏每回合重算；锁定是持续回写，不代表真正完成国家结晶或通关。
- 修改器退出时才恢复解锁补丁；若被强制结束，重开游戏即可恢复原版。
- 未签名的 exe 可能被 Defender 误报；可自行用源码构建。
- 已在 Windows 11 x64 实测（读取/写入/阶段/解药/解锁/菜单解锁/退出清理）；未做长时间稳定性与普通模式完整通关测试。

## 许可

- 本项目代码：MIT（见 [LICENSE](LICENSE)）。
- 字体：Inter（SIL OFL 1.1）、Geist Mono（SIL OFL 1.1）、HarmonyOS Sans SC（HarmonyOS Sans Fonts License Agreement，未修改原字体）。见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) 与 `licenses/`。

## 致谢

- 界面灵感：参考的 UI Beauty Atlas 参考图与 <https://adamperlis.com/> 的 Inter 字体/轻盈风格。
- 功能设计参考：v1.18 风灵月影修改器的八项功能名称与默认值（仅功能对照，未使用其代码和资源）。
- NDemic Creations 的 Plague Inc: Evolved。