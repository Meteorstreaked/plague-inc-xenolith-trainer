# Technical notes — Plague Inc: Evolved 1.24.0.9 trainer

Everything below was derived from the local installed copy of Plague Inc: Evolved 1.24.0.9 (Unity 6000.3.28f1, x64 Mono). Offsets apply **only to this version**. Absolute addresses (ASLR, managed heap) are never hard-coded.

## Runtime model

- Target: `PlagueIncEvolved.exe` (x64), open with a single `OpenProcess` handle (VM_READ | VM_WRITE | VM_OPERATION | QUERY_INFORMATION). The handle is closed in `DisposeAsync`.
- SDK references are given by **Mono class name / method signature**, not by address.
- Main source: `src/PlagueTrainer/Memory/TrainerLocator.cs`, `NativeMemory.cs`, `UnlockManager.cs`; backend: `src/PlagueTrainer/Services/RealTrainerBackend.cs`.

## Object graph and offsets

`SPDisease` (Mono managed object) has a reference to its `SPDiseaseData` at object+0x7a8; `SPDisease.diseaseType` reads from SPDiseaseData+0x2c8. `17` = XENOLITH_TYPE.

SPDiseaseData:

| Offset | Field | Use |
|---|---|---|
| +0x10 | id | 0 for the player disease |
| +0x14 | _evoPoints | DNA in normal modes / XNA in Xenolith |
| +0x20 / +0x24 | globalInfectiousness / Max | both written |
| +0x28 / +0x2c | globalSeverity / Max | both written |
| +0x30 / +0x34 | globalLethality / Max | both written |
| +0x38 | cureRequirements | used by the per-turn cure recalculation |
| +0x4c | globalCureResearch | = fraction × cureRequirements |
| +0x54 | cureCompletePercent | 0..1 |
| +0x80 | _turnNumber | diagnostics |
| +0x2c8 | diseaseType | 17 = Xenolith |

Disease (base class fields on the SPDisease object):

| Offset | Field |
|---|---|
| +0x438 | xenolithResearchStage (0 Investigate, 1 Research, 2 Deployment, 3 Complete) |
| +0x43c | crystalTerrainWeightedAvg (0..1) |
| +0x440 | xenolithInvestigating (0..1) |
| +0x444 | xenolithDeployment (0..1) |
| +0x41c | crystalCountries |
| +0x424 | totalMeteor |
| +0x42c | numInertCountries |

Offsets were cross-checked against a MonoClass field layout dump and with in-game writes + HUD screenshots. See docs/VERIFICATION.md.

## Locating the live player disease (first time / new game process)

1. Find the UTF-8 string `SPDisease\0` in committed private readable memory; scan qwords for pointers to that string; candidate MonoClass = ptr − 0x48. Validate `klass+0x48` is the class name and `klass+0x98` field array starts with `diseaseData@0x7a8`.
2. qwords == klass give candidate MonoVTables; qwords == those candidates give candidate SPDisease objects.
3. Sanity filter candidates on SPDiseaseData.DiseaseType 0..17, id==0, evoPoints 0..10,000,000, turn 0..50,000, cure 0..3, research stage 0..3, xeno floats 0..1. This filters out stale/copy objects.
4. Take the candidate referenced by `CPlayerInfoSteam.disease` (field offset 0x20). Without that live link the trainer does not bind numeric fields (the game is in a menu/preparation screen).
5. Cache {pid, process StartTimeTicks, SPDiseaseData, CPlayerInfoSteam} in `%LOCALAPPDATA%\PlagueTrainer\address-cache.txt`.

### Working-set scan and cache

- First scan uses `QueryWorkingSetEx` to read only resident pages (about 0.6 GB of ~2.9 GB committed private memory); a full pass is ~14 s in C#. Repeated scans or full scans would be much slower, hence the cache.
- On a later launch in the same game process, the cache is validated by StartTimeTicks and by `CPlayerInfoSteam.disease` (pid +0x20). If that field is null the trainer enters **menu mode** (connected, unlock works, numeric fields disabled).
- When `CPlayerInfoSteam.disease` changes (new match), the new SPDisease is bound by `TryBind` from that one pointer; no scan is needed. Same-process restarts measured ~1.4–2 s total to “已连接” (compared to ~14 s uncached).
- If the game process is restarted, the StartTimeTicks mismatch forces a fresh scan.

## Numeric writes (and game recalculation)

- DNA/XNA: int32 at SPDiseaseData+0x14.
- Infectivity/Severity/Lethality: write BOTH the base field and its `*Max`. The disease screen’s bars read the max; the min clamp would undo base-only writes. Example: writing 50 to the six fields makes the three bars read about 50%.
- Cure progress: `cureCompletePercent` at +0x54 is recomputed every turn as `globalCureResearch / cureRequirements`. Therefore the backend writes `globalCureResearch = (value/100) * cureRequirements` at +0x4c as well. This is why one-shot setting persists.
- Xenolith values (all 0..1 floats): +0x440 investigating, +0x444 deployment, +0x43c crystalTerrainWeightedAvg. Research stage is int32 at +0x438. Stage 1 reads 0x54 (cure %) for the HUD; stage 2 reads deployment.
- `crystalTerrainWeightedAvg` is recalculated from country data every turn; a lock keeps overwriting the aggregate but does not crystalize countries physically.
- Locks are re-applied before every snapshot read (UI timer every 500 ms). Locking targets user-chosen values; `SetValue` on a locked field also updates the lock target.

## Unlock getters (old options 6–8)

Unlock checks are Steam-backed managed getters. In the running process their JIT code is found with these 4 wildcard AOB patterns (wildcards are 64-bit embedded addresses):

| Getter | Size | hits observed |
|---|---|---|
| CPlayerInfoSteam.GetDiseaseUnlocked | 53 | 3 (main + 2 MP twins) |
| CPlayerInfoSteam.GetCureUnlocked | 77 | 1 |
| CPlayerInfoSteam.GetGeneUnlocked | 135 | 2 (main + 1 MP twin) |
| IPlayerInfo.HasUnlockedScenario | 97 | 1 |

The exact patterns are in `src/PlagueTrainer/Memory/UnlockManager.cs` (`P_Disease`, `P_Cure`, `P_Gene`, `P_Scenario`).

- Toggle on: scan all committed private executable regions (no working-set filter — getter pages may be paged out in the menu), validate the first 5 bytes equal `55 48 8B EC 48`, write `31 C0 B0 01 C3` (xor eax,eax; mov al,1; ret) with VirtualProtectEx RWX and FlushInstructionCache. Read back and verify.
- Toggle off or Dispose: write the original 5 bytes back and verify. This is verified to restore all 9 matched sites (4 main + MP twins) to `original`.
- Menu mode: unlocks are intentionally independent of having an active SPDisease. They work in the main menu / preparation screen; values stay locked until a match. If a getter is not yet JITed, prompt the user to open the disease/scenario list once.
- Patch hits include multiplayer-named twins because they have the same body. Only use offline single-player. No files or Steam data are modified.

## Things that were found by testing

- `SPDisease` and `SPDiseaseData` instances from previous matches may remain in the heap. Never select by “first hit” or by evo=0. Use CPlayerInfoSteam.disease.
- Same-process new game: `CPlayerInfoSteam` object persists, its disease pointer changes. Our cache follows that.
- After returning to main menu, `CPlayerInfoSteam.disease` becomes null; backend stays connected in menu mode (no false bind).
- A working-set-only AOB scan can miss getter code after the pages are paged out; unlock scanning therefore reads all executable committed private memory.
- `MoveNext` not relevant; no reflection over invalid list capacity (a research probe once caused a game crash in the previous session, fixed by only using bounds from the game). Current code never iterates managed lists.
## UI rendering / 60fps notes (v1.0.1)

- The five page views are created once in `MainWindow` (one persistent ContentControl per page VM) and toggled via `Visibility` using `CurrentPageKey` + `PageKeyVisibilityConverter`. The earlier single `ContentControl` recreated the entire page visual tree on every switch, which was the main source of page-switch jank.
- Card `DropShadowEffect`s use `RenderingBias="Performance"` (previously Quality). The outer window glow was removed entirely: `WindowFrame` has no effect, no corner radius, and the root has no 20 px margin. The window is now an opaque, non-layered 1240×780 window (`AllowsTransparency=False`, `WindowStyle=None`), with the same 978×680 page area as before. This also removes the transparent corner wedges.
- `--perf [report]` runs `Runtime/PerfRunner.cs`: it switches pages, drags a slider through its VM, and triggers a number animation while recording `CompositionTarget.Rendering` intervals (Sample backend, no screen input). Baseline page_switch 28.6 fps; current 59.7 fps. Full numbers and method in docs/VERIFICATION.md.
- The app icon lives in `src/PlagueTrainer/Assets/AppIcon.ico` (16/24/32/48/64/128/256) and `AppIcon.png`; it is set as `<ApplicationIcon>` in the csproj, `Window.Icon`, and the sidebar logo. `tools/make_icon.py` (kept in the development workspace) generated the assets with Pillow.

## v1.0.2: Mono fast paths (menu unlock + connection)

- **MonoJitWake** (`Memory/MonoJitWake.cs`): when an unlock AOB has no valid hit, the trainer allocates a 16 KB RWX scratch in the game process and runs one small x64 stub per call through `CreateRemoteThread`. The stub follows the sequence validated in `analysis/unlock_research/remote_mono.py`: `mono_get_root_domain` → `mono_thread_attach` → `mono_image_loaded("Assembly-CSharp")` → `mono_class_from_name` → `mono_class_get_method_from_name` → `mono_compile_method` (9 targets: the 4 core getters plus the 5 related/MP methods). Then the normal AOB scan patches all hits. Export offsets are those of `mono-2.0-bdwgc.dll` in 1.24.0.9; the DLL SHA-256 (`19e13b8c…114bf`) is checked before calling, otherwise the old “未找到解锁代码签名” message remains. `mono_thread_attach` is called inside each remote thread; every scratch is freed in `finally`.
- **localPlayerInfo fast path**: `TryGetLocalPlayerInfo` uses Mono static-field APIs (`mono_class_get_field_from_name`, `mono_class_vtable`, `mono_field_static_get_value`) to read `CGameManager.localPlayerInfo` → `CPlayerInfoSteam*`. If `.disease (+0x20)==0` the game is in a menu: attach without scanning. If it points to a sane SPDisease, bind via `TryBind` and cache. If `localPlayerInfo` is null (some pre-game select screens), attach in menu mode at once; while in menu mode without a pointer, poll every 2 s until the game sets it. If the Mono path is unavailable, the old `TryResolve`/working-set scan and address cache remain as fallback.
- **Measured (cold restarted PID 49408, SELECT A PLAGUE TYPE screen)**: ConnectAsync 0.11 s; Enable Diseases = 4 patches / 0.16 s, Scenarios = 1 / 0.03 s, Genes = 2 / 0.03 s (log `MonoJitWake: compiled=9 missing=0`); disable restores all. On a manually started Xenolith match, BackendProbe connected through localPlayerInfo in 0.2 s and all write/restore probes passed.
