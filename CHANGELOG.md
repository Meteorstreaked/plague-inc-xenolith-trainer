# Changelog / 更新日志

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