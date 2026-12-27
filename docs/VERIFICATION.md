# Verification notes — 2026-12-27

Final build tested on Windows 11 x64; game **Plague Inc: Evolved 1.24.0.9**, Unity 6000.3.28f1 (Mono), process `PlagueIncEvolved.exe` (PID 32868, one continuous game session).

Final asset SHA-256: `88CB7D336CF09A5BAB214AC95C99544E976DD9E51B0AAFACB3F197F6E862173D` (160,017,568 bytes). It is uploaded in the GitHub Release.

## Connected to a real game state

- `RealTrainerBackend` resolved SPDisease `0x204B3355000`, diseaseData `0x204B662E000`, CPlayerInfoSteam `0x204B816B7E0` (xeno type 17) from a fresh scan during verification; the real-capture screenshot shows PID 32868, XNA 10, research stage 0/3.
- The six screenshots in `docs/screenshots/` are actual WPF `RenderTargetBitmap` captures (2560×1640) while connected via the real backend.
- In-capture "unlock all" returned success and all three toggles showed on (3/3). After exit, independent Mono getter reads confirmed all 9 patched sites were `original` again.

## Value writes (probe, then restored)

```
initial:  evo=10 inf=0 sev=0 leth=0 cure=0 inv=0 stage=0/3 dep=0 cta=0
set XNA 777 => evo=777; restored to 10
set inf/sev/leth 50 => 50/50/50; restored to 0
stage=1 + cure 50 => stage=1/3 cure=50; restored to 0
deployment=50 => 50; restored to 0
lock inf=42 => snapshot 42; unlock switch off; value restored to 0
```

- Before/after base+max stats were both written (`global*` and `global*Max`) so the HUD bars reflect the values.
- On another run, `SP+0x440=0.5` displayed “调查中 50.1%”; `SP+0x438=1` with `globalCureResearch = 0.5 × cureRequirements` displayed “研发中 50.0%”; `stage=2, SP+0x444=0.5` displayed “干扰器 50.0%”; writing cureCompletePercent directly (without globalCureResearch) got overwritten at turn end — confirming the synced write is needed.
- After the probe everything was restored: evo 10, inf/sev/leth 0, cure 0, globalCureResearch 0, stage 0, deployment 0, investigating 0.001721096.

## Menu-mode and cache (the part that matters for “unlock before playing”)

- On the single-player preparation screen (CPlayerInfoSteam.disease == null): ConnectAsync success, snapshot IsConnected=true, MatchState=`等待进入对局 · 解锁可用`, 0.06 s from cache.
- SetValue in this state correctly fails with “当前不在对局中…”; unlock commands do not need a disease.
- At that screen: Enable Diseases -> success “已启用 · 4 处补丁” (0.08 s); Enable Scenarios -> 1 patch; Enable Genes -> 2 patches; snapshot flags True/True/True; Disable all -> restored original (False/False/False).
- Independent AOB check at the same menu found hit counts 3 / 1 / 2 / 1 for the 4 getters (including MP twins) after switching the scanner to full executable memory. The working-set-only filter was removed for AOB scanning because it missed code in the menu.
- After entering a new Xenolith match, the cache path re-bound automatically from the same CPlayerInfoSteam address to the new SPDisease (0x204B7E1A800 / data 0x204B7E64000) in 0.28 s (probe).
- Normal launch of the final single-file exe in the menu: connected in 2.0 s including WPF startup; CloseMainWindow -> exit code 0, no PlagueTrainer/dotnet leftover. A second in-match launch after caching connected in 1.4 s.

## Something fixed during verification

- First connection after a fresh game process is ~14 s because it dynamically resolves MonoClass/vtable/instances. After that the address cache makes reopening ~1–2 s; a new match in the same process is also quick because CPlayerInfoSteam.disease is followed.
- Before this fix, the resolver would retry a long time on the gene-selection/menu screen, and could accept a stale SPDisease candidate when no live CPlayerInfoSteam.disease was present. After the fix, only an active `CPlayerInfoSteam.disease` bind is accepted for numeric edits; menu connection stays separate and unlock works there.

## Known non-covered items

- Global hotkeys were compiled and registered via RegisterHotKey/WM_HOTKEY in the final app, but not individually pressed on a physical keyboard during verification.
- The WPF self-test has 4 known automation failures: `ToggleButtonAutomationPeer.Toggle()` flips IsChecked without invoking CheckBox.Command (a WPF behavior), not a layout/build failure. Real pointer clicks use the standard CheckBox.OnClick → Command path.
- No long-duration stability soak and no full normal-mode playthrough; the Xenolith path was tested end-to-end at the field level.
- During research one early Mono-reflection probe crashed the game once (the old process). The game was restarted; all subsequent testing on the new process ran without crash. Pre-test registry and log backup were kept locally; they are not part of this repository.