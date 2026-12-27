# Changelog / 更新日志

## v1.0.2 — 2026-12-27

### Fixed / 修复
- **全新游戏进程在菜单点解锁会报“未找到解锁代码签名”**：解锁 getter 此时尚未 JIT。现在 AOB 缺命中时自动在游戏进程内通过 Mono 运行时 `mono_compile_method` 编译 9 个相关 getter（日志 `MonoJitWake: compiled=9 missing=0`），随后 AOB 打补丁。**不用先进对局**。
- **冷启动连接慢 / 反复扫描**：优先用 Mono 静态字段读 `CGameManager.localPlayerInfo` → `CPlayerInfoSteam.disease`；菜单态直接附着（实测 0.09–0.11s），对局中直接绑定（实测 0.2s）。`localPlayerInfo` 为 null 时每 2 秒轮询直到游戏赋值；不再反复做 14 秒 TryResolve 扫描。

### Changed / 变更
- 版本号升至 1.0.2；地址缓存 / 14 秒全量扫描仍保留，作为 Mono 快通道不可用时的 fallback。
- UI 不变（v1.0.1 的图标 / 60fps / 提示音 / 直角窗口全部保留）；截图仅页脚升至 v1.0.2。
- 重新生成 6 张 Sample 截图（2480×1560）。

### Verification
- 新重启 PID 49408，位于 SELECT A PLAGUE TYPE：MenuProbe connect 0.11s；SetValue 被拒（不在对局）；Enable Diseases 4 处 / Scenarios 1 处 / Genes 2 处；Disable 恢复原版；整段 0.5s。
- PID 8212：手动走到 Xenolith 开局提示，`localPlayerInfo=0x20BCE0FAA20`、`disease=0x20BD0505000`；BackendProbe 0.2s 连接，XNA→777、三围→50、stage1+cure50、部署50、锁定 inf42 全部通过并还原。
- `--selftest` 仍 50 PASS / 4 已知 ToggleButtonAutomationPeer 自动化限制 FAIL。

### Release asset
- `PlagueTrainer.exe` (160,484,512 bytes)  
  `SHA256 691EAA9F6C342E821A7F05C564CA88EC94F4EE00658D87DC184A7EA95609C626`
- `SHA256SUMS.txt`

## v1.0.1 — 2026-12-27

### Added / 新增
- 应用图标：紫蓝渐变圆角底 + 白色切面水晶 + 星芒；`AppIcon.ico` 多尺寸（16–256）嵌入 exe，并用于窗口图标与侧栏 Logo。
- `--perf [report]` 帧率基准：用 `CompositionTarget.Rendering` 记录切页 / 拖滑块 / 数字滚动帧间隔。
- `CHANGELOG.md`、`docs/app-icon.png` 与 v1.0.1 的截图/验证数据。

### Changed / 变更
- 性能：五个页面实例常驻，只切换 `Visibility`，不再每次切页重建视觉树；卡片阴影 `RenderingBias=Performance`；窗口改为全不透明直角非分层窗口（`AllowsTransparency=False`）。切页约 **28.6 → 59.7 fps**，滑块 95 → 133 fps，数字滚动 69 → 91 fps。
- 提示音：左侧导航、普通数值应用/写入、连接状态变化均静音；只在启用 / 禁用功能（锁定 / 解锁开关、解除全部锁定、一键解锁 / 还原）时播放。设置页的“试听”保留，用于调音量/音色。
- 外观：删掉窗口外圈高透明流光、20px 阴影留白与四角透明楔形；窗口 1240×780 直角、贴边填满（内部 layout 仍为 978×680）。
- 版本号升至 1.0.1（csproj / manifest / 界面页脚）。

### Fixed / 修复
- 修复 v1.0.0 之前“菜单/基因选择界面连接不上或误连残留旧对象”：菜单态可连接并使用解锁；数值区等待进入对局后由 `CPlayerInfoSteam.disease` 自动绑定。
- 修复 AOB 解锁扫描因工作集常驻页过滤漏掉已 JIT getter 的问题：解锁扫描现在遍历全部 executable private 内存。
- 修复同一次游戏进程内重新打开要重新扫描 14 秒：加入地址缓存（同进程重开约 1–2 秒）。

### Release asset
- `PlagueTrainer.exe` (160,472,224 bytes)  
  `SHA256 09A6EECAFF1896610570C2BD72E9381779E87674104C975D6542D1C6319CC244`
- `SHA256SUMS.txt`（交付目录内全部文件校验）

## v1.0.0 — 2026-12-27

首个公开版本：原版 8 项 + 异星晶（XNA / 调查 / 研究阶段 / 部署 / 异星化）+ 解药进度；菜单态解锁；地址缓存；锁定与全局热键；WPF 浅色玻璃拟态界面。

- Release asset SHA-256: `88CB7D336CF09A5BAB214AC95C99544E976DD9E51B0AAFACB3F197F6E862173D`
- 建议新用户直接下载最新 v1.0.1。