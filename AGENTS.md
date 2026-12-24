# Project Rules — Bedroom Doll Game (Unity 6 URP, PC)
- World scale: 10x real-world scale. Player cloth doll height is ~1.2–1.5 Unity units.
- Project layout: Custom assets live under `Assets/_Project/`.
  - Script folders: `Core/`, `Player/`, `AI/`, `Interactions/`, `Systems/`, `Editor/`.
- Allowed edit zones: Create or edit files inside `Assets/_Project/Scripts/` (including `Editor/`).
- Restricted zones: Do not manually edit `.meta`, `.unity`, `.prefab`, `Library/`, `Logs/`, `Temp/`, `Builds/`, or `Packages/manifest.json` unless explicitly approved.
- Context hygiene: Exclude `Library/`, `Temp/`, `Logs/`, `Builds/`, and binary art files from broad context scans.
- Installed packages baseline: URP `17.0.4`, Shader Graph `17.0.4`, Input System `1.20.0`, AI Navigation `2.0.14`, Cinemachine (verify exact installed version/API before writing camera scripts).
- Architecture: Keep scripts modular and single-responsibility using interfaces (`IInteractable`, `ILightZone`), centralized events (`NoiseSystem`), and ScriptableObjects for data/config.
- API safety: Target Unity 6 URP and verify installed package namespaces before generating code.
- Workflow: Present a brief plan before multi-file changes. Fix compile errors surgically without rewriting unrelated working scripts.
- Unity MCP fallback: If native `unityMCP` tools are not attached in a session, use `Tools/Python/unity_cmd.py` (connects directly via stdio to Unity's `StdioBridgeHost` on port `6400`).
  - List tools: `python Tools/Python/unity_cmd.py list`
  - Call tool: `python Tools/Python/unity_cmd.py call <tool_name> '<json_args>'`

## Autonomous MCP Verification Gate (Every Task — Non-Negotiable)
Before concluding or pausing at `[STOP-GATE]` on **any** gameplay, animation, physics, camera, or level-design task, you MUST run an automated bug-hunt via `unityMCP` (or `Tools/Python/unity_cmd.py`):
1. **Run Relevant `SeamkeepMCPDiagnostics` Probes** (native MCP tools or `Tools/Seamkeep/QA/*` menu items):
   - `seamkeep_foot_slide_audit` (Walk/Crouch/Push planted-foot slip `<= 0.06 UU`, Run `<= 0.09 UU`, zero pre-brace Push sliding)
   - `seamkeep_contact_clipping_audit` (Push hand/head/chest penetration `<= 0.025 UU`, Crouch ceiling clearance, clean LedgeClimb)
   - `seamkeep_camera_occlusion_audit` (0 occluded orbit angles & 0 near-plane clips in open space and crouch tunnels)
   - `seamkeep_capture_contact_closeups` (saves `QA_Reports/qa_closeup_push_hands.png`, `qa_closeup_push_feet.png`, `qa_closeup_crouch.png`)
   - `seamkeep_scene_readiness_audit` (0 missing/pink materials, 0 missing scripts, 0 props floating `> 0.01 UU`, 0 missing walkable colliders, `>= 60 FPS` after warmup)
2. **Console & Visual Gate**:
   - Run `read_console` and verify **0 errors and 0 warnings**.
   - Visually inspect live PlayMode close-up (`qa_closeup_*.png`) and overview/filmstrip screenshots with `read_file` before reporting success.
3. **Autonomous Self-Correction Loop**:
   - If **any** probe hard-fails or visual inspection reveals clipping, foot-sliding, camera occlusion, floating props, or Console warnings, diagnose and fix the root cause autonomously (up to **3 attempts**) and re-verify until all gates pass — never hand a buggy build to the user.
