# 验证记录 · 2026-12-27

最终交付（v1.0.2）：`PlagueTrainer.exe` · 160,484,512 字节 · SHA-256 `691EAA9F6C342E821A7F05C564CA88EC94F4EE00658D87DC184A7EA95609C626`。

## 环境
- 游戏：Plague Inc Evolved 1.24.0.9，Unity 6000.3.28f1 (Mono)，x64；进程 `PlagueIncEvolved.exe`（PID 32868，本次测试）。
- 操作系统：Windows 11。反编译源：`Assembly-CSharp.dll`。
- 交付自包含单文件（Win x64 .NET 10 WPF，字体/音效嵌入）；无安装器、无外部运行时依赖。

## 最终单文件 exe 的真实后端 capture
- 命令：`PlagueTrainer.exe --capture <dir>`（环境变量 `PLAGUETRAINER_REAL_CAPTURE=1` 强制真实后端；默认 `--capture` 仍走 Sample，仅用于离线截图）。
- 日志：21:22:13.178 FindGamePid => 32868；21:22:26.168 Attach result OK；sp=0x204B3355000，data=0x204B662E000，playerinfo=0x204B816B7E0，xeno=True，evo=10，stage=0。
- `verification/real-capture/01-overview.png` 已显示：已连接、PID 32868、异星晶、XNA 10、DNA 10、调查中 0.2%、研究阶段 0/3、异星化 0%。
- capture 中 UI 执行“一键解锁全部”：`state after capture: unlocked=3/3, enabled=3/13`，成功截图 `05-unlock-all-toast.png`。
- 进程退出后，独立 unlock 状态工具复读 9 个 getter 全部 `original`（补丁成功恢复）；`Get-Process dotnet,PlagueTrainer` 为空。

## 真实后端字段写入探针（BackendProbe，PID 32868，测试后已还原）
```
initial: evo=10 inf=0 sev=0 leth=0 cure=0 inv=0.2 stage=0/3 dep=0 cta=0 unlocked=False/False/False
set XNA 777 => True | 已写入 XNA 点数 = 777
after: evo=777 inf=0 sev=0 leth=0 cure=0 inv=0.2 stage=0/3 dep=0 cta=0
set inf/sev/leth 50: evo=10 inf=50 sev=50 leth=50 cure=0 inv=0.2 stage=0/3 dep=0
stage=1 cure=50: evo=10 inf=0 sev=0 leth=0 cure=50 inv=0.2 stage=1/3 dep=0
deployment=50: evo=10 ... stage=0/3 dep=50
restored: evo=10 inf=0 sev=0 leth=0 cure=0 inv=0.2 stage=0/3 dep=0
lock inf=42: inf=42; unlock inf: inf=42（暂停中不会回退），随后写回 0。
```
- 探针结束后直接读内存复核：evo=10，inf=0，sev=0，leth=0，cure=0，gcr=0，stage=0，dep=0，inv=0.001721096。
- 备注：`inv=0.2` 是 snapshot 按 1 位小数显示（原始 0.001721...×100 = 0.17% → 显示 0.2）。

## 内存研究员独立验证（Python 写层，供对照；详见 docs/MEMORY_MAP.md）
- `SPDisease 0x204b3355000`、`diseaseData 0x204b662e000`、`CPlayerInfoSteam 0x204b816b7e0`；`diseaseType`（SPDiseaseData+0x2c8）=17。
- `SP+0x440=0.5` → HUD 调查中 50.1%；`DD+0x14=777` → HUD XNA 777；`stage=1 + globalCureResearch=0.5×cureRequirements` → 过关后 HUD 研发中 50.0%；`stage=2 + SP+0x444=0.5` → HUD 干扰器 50.0%；inf/sev/leth 的 base+Max 全 50 → 疾病界面三条约 50%。
- `cureCompletePercent` 每回合末由 `globalCureResearch / cureRequirements` 重算（0x54、0x4c、0x38）；`crystalTerrainWeightedAvg` 每回合按国家重算，`xenolithInvestigating`/`xenolithDeployment` 每回合微增——所以提供锁定。

## 已验证 / 未覆盖（诚实说明）
- 已验证：单文件 exe 正常启动、真实 backend 连接（约 14s 的首次常驻页扫描）、读取真实异星晶对局、写 evo/三围/阶段/解药/部署、锁定回写、解锁 AOB 全开、退出恢复原字节、退出后无残留进程。
- 未用真实人工键盘逐键测试全局热键；代码使用 RegisterHotKey + WM_HOTKEY→现有 HandleHotkey，已编译并随 exe 运行。
- `--selftest` 有 4 个已知失败：WPF ToggleButtonAutomationPeer.Toggle() 不执行 CheckBox.Command（仅翻转 IsChecked），不是布局或编译问题；真实鼠标点击走 CheckBox.OnClick→Command。
- 未做长时间稳定性/普通模式完整通关测试；`CrystalTerrainWeightedAvg` 只验证了字段写入与单位，不保证直接改它就能达成胜利（游戏按国家数据每回合重算）。
- 测试期间曾因研究脚本越界读取导致游戏崩溃一次（旧 PID 1316），已重启；之后所有验证（PID 32868）未再崩溃。
- 当前游戏仍停在暂停状态（PID 32868，turn 35 / 31-1-2027，字段值均已还原）。地图上可能残留一次验证造成的部署环视觉效果；要干净画面可重开一局。

## 备份
- 测试前注册表与日志备份：`../plague_trainer_work/backup_before_test/`（HKCU_Ndemic_Creations.reg、Player_log_before_test.log、baseline_sha256.txt）。
## 正常启动冒烟（无参数）
- 21:23:36 启动最终 exe（PID 39940）→ 21:23:49 日志 `Connected pid=32868 sp=0x204B3355000 data=0x204B662E000 playerinfo=0x204B816B7E0 xeno=True evo=10 stage=0` → `CloseMainWindow=True` → `HasExited=True exitCode=0` → `leftover=0`；游戏仍 Responding。

## 21:39 连接速度与“不在对局中误连”修复
- 用户反馈连接耗时很久。现场：21:31:45–21:32:18 的日志出现多次 `SPDisease 类校验失败` 后，最终以 `playerinfo=0` 连接。实际当时游戏停在基因选择/菜单界面（`CPlayerInfoSteam.disease(+0x20)==0`），旧逻辑在无活跃对局时会重试并把一个残留旧对象当作当前疾病；这是 bug。
- 修复：`TryResolve` 现在必须找到 `CPlayerInfoSteam.disease -> 候选 SPDisease` 的活跃链接，否则立即返回“当前不在对局中，进入一局游戏后会自动连接。”；不再接受单个 sane 候选兜底。
- 加入 `%LOCALAPPDATA%\PlagueTrainer\address-cache.txt`：记录 pid、进程 StartTimeTicks、CPlayerInfoSteam 指针；每次连接先读 `pi+0x20`。为 0 时 0.19 秒内提示不在对局；进入新对局后它指向新 SPDisease（0x204B7E1A800 / data 0x204B7E64000），无需扫描直接绑定（BackendProbe 0.28 秒完成连接）。
- 重新以最终单文件 exe 正常启动：21:39:12.173→21:39:12.203 connected（日志 cache hit；从启动到看到已连接 1.48 秒，含 .NET/WPF 启动）；随后 CloseMainWindow → 退出码 0、无残留。
- 新对局中 probe 初次读到的 infectivity 42 是之前 `Select-Object -First` 截断探针遗留；已改回 base/max=0 并暂停（新对局日期 6-1-2027）。
- 新 exe SHA-256（21:39 发布）：`7D53276B...`（以文件 SHA256SUMS.txt 为准）。

## 21:43 菜单态解锁修复（用户要求：在菜单就解锁再进游戏）
- 问题：21:39 的版本虽然不再误连旧疾病，但 `ConnectAsync` 只在有活跃对局时返回成功，主菜单/基因选择界面无法使用解锁页——不符合“先在菜单解锁再选病原体”的需求。
- 修复后的状态机：进程可附着时即可 `IsConnected=true`（无活跃对局时 snapshot.MatchState=`等待进入对局 · 解锁可用`）；`SetUnlockCommand` 不依赖 `disease` 绑定，三项解锁可照常使用；`SetValueCommand`/锁在菜单态返回“当前不在对局中…”。进入对局后通过缓存 `CPlayerInfoSteam.disease(+0x20)` 或后台 TryResolve 自动绑定，数值区自动恢复。
- 另修复：`UnlockManager.FindAob` 之前在菜单会因 QueryWorkingSetEx 常驻页过滤漏掉已 JIT 的解锁 getter（独立 unlock_tool 的 AOB 显示 4 条都在：3/1/2/1 命中）。现在 AOB 扫描全量 executable private 内存（不再用 WS 过滤），0.03–0.08 秒完成。
- MenuProbe（PS 21:43 当前位于“单人游戏”准备页面）结果：ConnectAsync Success=True “主菜单 / 准备界面（解锁可用）”，0.06s；SetValue 被拒并提示；Enable Diseases “已启用 · 4 处补丁” 0.08s → flags True/False/False；Enable Scenarios “已启用 · 1 处补丁”；Enable Genes “已启用 · 2 处补丁” → True/True/True；Disable 全部成功恢复原版 → False/False/False；Dispose 正常。
- 验证前后游戏均未崩溃；随后把游戏留在“单人游戏”准备菜单界面。

## 21:59 v1.0.1：图标 / 60fps / 提示音
- 图标：`Assets/AppIcon.ico`（16/24/32/48/64/128/256 多尺寸）已通过 `<ApplicationIcon>` 嵌入 exe，窗口 `Icon` 与侧栏 Logo 同步换成新图（紫蓝渐变圆角 + 白晶面 + 星芒）。
- 性能基准：新增 `--perf`（`Runtime/PerfRunner.cs`，CompositionTarget.Rendering 真实帧间隔，Sample 后端，窗口 1280×820）。优化前：page_switch 28.6fps（mean 35.0ms, 57 帧>33ms）；slider_drag 95.1fps；number_animation 68.9fps。
- 改动：阴影 RenderingBias Quality→Performance（page_switch 39.7）；5 页面常驻只切 Visibility（约 63.6）；删除窗口外圈光晕、改直角后，把窗口改为 `AllowsTransparency=False` 的非分层不透明窗口：最终 **page_switch 59.7fps（mean 16.7ms, median 13.1ms）**，slider_drag 133.1fps，number_animation 90.8fps。整个过程测量有波动（系统还在跑游戏），但相对基线提升约 2× / 1.4× / 1.3×。
- 外观：WindowFrame 的 Shadow.Window Effect、CaptureRoot Margin=20、WindowFrame CornerRadius=30 全部移除，窗口 1240×780；四角完全填满、无外圈透明流光；内部布局仍为 978×680 pageHost（与之前一致）。
- 最终截图 2480×1560（2× DPI）；源窗口 1240×780。
- 音效：移除左侧导航 `SelectedNav` 的 Tap 音；移除连接状态/普通数值应用/写入/异星拉满的成功与警示音；保留锁定/解锁开关（Success/Tap）、解除全部锁定、一键解锁/还原、提示音开关及试听。设置文案改为“只在启用 / 禁用锁定、解锁等功能时播放…”。
- 回归：v1.0.1 编译 0 warnings/0 errors；`--selftest` 仍为 50 PASS / 4 已知 ToggleButtonAutomationPeer 自动化限制 FAIL；`--capture` 六张图生成成功。

## 22:19 v1.0.2：冷进程主菜单自动 JIT 解锁 + localPlayerInfo 秒连
- 用户截图（新进程 43024）显示：主菜单点“全部解锁”提示“未找到解锁代码签名”。原因：重启后的游戏进程尚未调用/未 JIT 解锁 getter；原 AOB 只能找到已 JIT 代码。
- 修复 1（MonoJitWake.cs）：AOB 缺命中时，在游戏进程内分配 16KB 临时代码，`CreateRemoteThread` 调 Mono 导出：`mono_get_root_domain` → `mono_thread_attach` → `mono_image_loaded("Assembly-CSharp")` → `mono_class_from_name` → `mono_class_get_method_from_name` → `mono_compile_method`（9 个目标，含 MP twins）。仅当 `mono-2.0-bdwgc.dll` SHA-256 等于 `19e13b8c…114bf` 时启用（偏移绑定 1.24.0.9）。
- 修复 2（TryGetLocalPlayerInfo）：用 Mono 静态字段 API 读 `CGameManager.localPlayerInfo` → `CPlayerInfoSteam.disease(+0x20)`；菜单（disease=0）直接进入菜单态，不再做 14 秒对象扫描；对局中直接绑定。菜单里 localPlayerInfo 为 null 时，每 2 秒轮询一次，等游戏赋值。
- 测试 A（全新重启 PID 49408，处于 SELECT A PLAGUE TYPE / 主菜单准备界面）：MenuProbe `ConnectAsync` 0.11 秒；`SetValue` 被拒（当前不在对局中）；Enable Diseases “4 处补丁 0.16s”；Enable Scenarios “1 处补丁”；Enable Genes “2 处补丁”；三项 flags True/True/True；Disable 全部恢复原版；整段 0.5 秒。backend.log 记录 `MonoJitWake: compiled=9 missing=0`。
- 测试 B（PID 8212，重启后手动走到异星晶对局，localPlayerInfo=0x20BCE0FAA20，走到发现近地天体提示时 disease=0x20BD0505000）：BackendProbe 从 localPlayerInfo 快通道连接仅 0.2 秒，读 initial evo=10 inf=0 sev=0 leth=0 cure=0 inv=0 stage=0/3；XNA→777、三围→50、stage1+cure50、部署50、锁定 inf42 等全部成功并按时还原；dispose 后状态还原。
- 测试 C（PID 8212，菜单状态 localPlayerInfo 变 null 后）：connect 0.09 秒，ReadState 不再反复 14s 扫描；Enable 三项照常。
- 回归：v1.0.2 编译 0 warnings/0 errors；`--capture` Sample 6 张 2480×1560 重新生成（页脚 v1.0.2）。
