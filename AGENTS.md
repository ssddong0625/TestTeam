# AGENTS.md

## Project Summary
- This repository is a Steam-targeted Unity 2022 co-op space game project.
- Unity and rendering-pipeline version references in this document should be interpreted against the project's URP baseline.
- Core loop: use suit fuel to travel between stations -> maintain a tether connection -> collect scrap and repair stations -> move to the next objective.
- The art direction is casual. Readability, responsiveness, and clarity in co-op gameplay matter more than visual complexity.
- Development model: team development with feature branches, followed by code review before integration.
- Default networking assumption, unless the codebase clearly says otherwise: FishNet + Steam lobby/relay with a host-authoritative session.

## Development Priorities
1. Player movement feel
2. Clarity and stability of player state transitions (FSM)
3. Correctness of tether gameplay logic
4. Consistency of network authority
5. Performance optimization, especially hot paths / networking / physics / GC
6. One polished vertical slice over broad unfinished content
7. Visual polish comes last

## Core Development Principles
- Players must be managed through an explicit FSM (Finite State Machine).
- Do not handle player movement, interaction, tethering, jet movement, repair, and carrying states through mixed boolean flag combinations.
- State transitions must be explicit, and responsibilities for Enter, Tick/Update, and Exit must be separated.
- In networked gameplay, host authority is the source of truth.
- Presentation must follow gameplay state, and the presentation layer must never become the source of gameplay truth.
- Optimization is not last-minute patchwork. It must be considered from the design stage.

## Player FSM Architecture Rules
- Use an FSM-based structure for the player.
- Recommended example states:
  - `IdleState`
  - `GroundMoveState`
  - `JumpState`
  - `ZeroGravityDriftState`
  - `JetpackMoveState`
  - `TetherConstrainedState`
  - `CarryState`
  - `RepairState`
  - `StunnedState`
  - `DeadState`
- Keep the number of states limited to what gameplay actually needs, and do not over-separate presentation-only states.
- A single state should represent one primary movement or action meaning.
- Do not casually allow stacked hybrid states such as "jumping, repairing, using a jetpack, and being tether-pulled at the same time."
- If concurrency is unavoidable, handle it using one of these approaches:
  - Parent FSM + substate
  - Separate Locomotion FSM and Interaction FSM
  - Explicit modifier layers
- FSM transitions must expose their conditions and must not change through implicit side effects.
- Transition conditions should be centralized or at least traceable.
- Do not use Animator transitions as the source of truth for gameplay state transitions.
- Animation is an output that reflects FSM results.
- In a networked environment, distinguish the following for FSM-related gameplay state:
  - Local input state
  - Authority state (host truth)
  - Replicated state (remote-visible state)
- Whenever FSM state changes are introduced, always review:
  1. Who decides the state transition
  2. Which state must be replicated
  3. Which state must be restored for late join
  4. What happens if disconnect, respawn, or ownership change occurs during the transition

## Player Code Structure Rules
- Do not create a giant `PlayerController`.
- Preserve separation of responsibilities. Recommended structure:
  - `PlayerInputReader` (input handling)
  - `PlayerStateMachine` (FSM management)
  - `PlayerMotor` (movement logic)
  - `PlayerFuel` (fuel management)
  - `PlayerInteraction` (interaction)
  - `PlayerTether` (tether logic)
  - `PlayerNetworkState` (network state)
  - `PlayerPresentation` (animation / VFX / camera feedback)
- Keep MonoBehaviours thin.
- Put gameplay rules and calculation logic into pure C# classes or focused systems whenever possible.
- Keep FSM state classes clear and lightweight.
- Avoid designs where a state class directly references every other system.
- Prefer composition over inheritance.

## Optimization Priority Rules
- This project treats optimization as an important principle. Write code with cost awareness from the beginning.
- Treat the following as hot paths in particular:
  - `Update`
  - `LateUpdate`
  - `FixedUpdate`
  - Network tick / replication handling
  - Repeated physics query sections
  - Player movement and tether calculations
- Avoid the following in hot paths:
  - LINQ
  - Closures
  - Boxing
  - Repeated delegate allocations
  - Unnecessary string creation
  - Per-frame `new`
  - Repeated `GetComponent`
  - `GameObject.Find`
  - `FindObjectOfType`
- Cache references whenever they can be cached.
- Do not recalculate every frame values that only need to be computed once during a state transition.
- Replicate only the minimum required gameplay state over the network.
- Do not try to cover up problems by frequently replicating whole Transforms.
- Tether state, player state, and repair progress should be handled in compressed, state-based forms whenever possible.
- Perform physics work only when needed, and avoid persistent broad-phase overuse.
- If collision checks repeat, review layers, masks, caches, and frequency control first.
- Use ScriptableObjects for static configuration values, not as shared runtime session state containers that change constantly.
- Even if this is not a mobile target, always design with co-op multiplayer object-count growth in mind.
- Do not follow "build it first, optimize later." At minimum, enforce these from the first implementation:
  - Minimize allocations
  - Cache references
  - Separate state
  - Minimize network payloads
  - Separate presentation from gameplay

## Non-Negotiable Architecture Rules
- The visual side of the tether exists for presentation only.
- Never treat rope rendering, spline points, or rope segment Transforms as the source of gameplay truth.
- For tether state, only network the gameplay-meaningful data below:
  - Connected peers
  - Maximum tether length
  - Tension / slack state
  - Break state
  - Forced pull / constraint state
- The following must always be host-authoritative state:
  - Fuel
  - Repair progress
  - Item ownership
  - Station state
  - Win / loss progression state
  - Core FSM states that carry gameplay meaning
- Do not try to solve major gameplay problems through Transform synchronization.
- For scene and prefab references, use `[SerializeField] private` fields by default.
- Do not over-concentrate shared mutable session state into static singletons.

## Repository Structure Guidelines
- Prefer organizing code under feature folders rather than dumping it into generic folders such as `Managers`, `Helpers`, or `Utilities`.
- Recommended structure:
  - `Assets/Game/Features/Player`
  - `Assets/Game/Features/Tether`
  - `Assets/Game/Features/Fuel`
  - `Assets/Game/Features/Scavenge`
  - `Assets/Game/Features/Repair`
  - `Assets/Game/Features/Stations`
  - `Assets/Game/Netcode`
  - `Assets/Game/Shared`
  - `Assets/Game/Scenes/Testbeds`
  - `Assets/Game/Scenes/VerticalSlice`
- Keep player FSM-related code under `Assets/Game/Features/Player` whenever possible.
- Organize state files by feature and prevent near-duplicate state class files from growing without discipline.
- Each high-risk feature should have an isolated test scene or sandbox scene before being integrated into a shared playable scene.
- Unless the task explicitly asks for integration, do not modify the shared integration scene.

## Networking Rules
- Input is handled locally. Host authority is the source of truth for gameplay.
- Clearly separate input capture, simulation, replication, reconciliation, and presentation.
- Whenever you add a new network feature, document all four of the following:
  1. Authority owner
  2. Replicated state
  3. One-shot RPC or event message
  4. Recovery behavior for reconnect, respawn, or late join
- Do not network the full rope physics state as truth.
- Prefer deterministic or constrained gameplay rules over visually impressive but unstable simulation.
- When changing network interactions, always consider:
  - Host point of view
  - Owning client point of view
  - Remote client point of view
  - Behavior under packet delay / packet loss
  - State recovery on reconnect / late join
- Do not mix RPC side effects and local prediction logic in the same method.
- Prioritize state replication over visual replication.
- For FSM state transitions in networked systems, define "what is actually possible" before "what should be shown."

## Tether Rules
- Tether gameplay constraints come first, and visual effects are secondary.
- Do not treat rope segments, spline points, or LineRenderer positions as network truth.
- Prioritize gameplay states such as slack, tension, pull, hard limit, and break.
- Keep tether calculations isolated from camera feedback, animation, and VFX.
- Define the relationship between player FSM and tether behavior explicitly.
  - Example: does tether tension restrict movement state?
  - Example: does tether limitation change during `CarryState`?
  - Example: does the tether correct jetpack movement?
- Every change in this area must be tested under these conditions:
  - One player is moving while the other is idle
  - Two players move in opposite directions
  - Pick-up / carry state is active
  - Movement occurs under limited fuel
  - Players move between grounded gravity and zero-gravity states

## Unity Editing Rules
- Make only the smallest change necessary to solve the task.
- Preserve prefab and scene references so they do not break.
- Do not rename files or move them unless the task truly requires it.
- Do not rename serialized fields without calling out migration risk.
- If you are modifying code inside a specific feature folder, keep new code in that same feature folder unless it is clearly shared functionality.
- For player state-related changes, do not heavily reshape Animator, Input, Motor, and Netcode all at once. Split the work into small changes centered on state transitions.
- Do not bake scene-dependent logic directly into state classes.
- Use explicit state transitions for gameplay state changes.

## Testing and Validation
- Only run commands that are already configured in the repository or explicitly listed here.
- If an exact command has not been established yet, do not invent one. Explain what must be validated manually instead.
- If `UNITY_EDITOR_PATH` is configured, the recommended headless test commands are:
  - EditMode:
    - `"$UNITY_EDITOR_PATH" -batchmode -nographics -quit -projectPath . -runTests -testPlatform EditMode -testResults ./Logs/editmode-results.xml`
  - PlayMode:
    - `"$UNITY_EDITOR_PATH" -batchmode -nographics -quit -projectPath . -runTests -testPlatform PlayMode -testResults ./Logs/playmode-results.xml`
- Before touching the main playable scene, validate movement, FSM, tether, and networking changes in at least a 2-player test scene.
- For collection, carrying, repair, and station changes, validate host/client ownership and state consistency.
- Minimum validation checklist for player FSM changes:
  - Do Enter and Exit happen exactly once?
  - Are transition conditions free from duplicate triggering?
  - Does the remote client observe the same gameplay state?
  - Is the correct state restored after respawn or reconnect?
  - Do GC allocations spike during state transitions?
- Unless the task explicitly requests it, do not run a full game build.

## Code Style
- Private fields: `_camelCase`
- Local variables and parameters: `camelCase`
- Methods, classes, structs, enums, and properties: `PascalCase`
- Constants: `UPPER_SNAKE_CASE`
- Prefer clear names over ambiguous abbreviations.
- Name boolean flags so their state meaning is obvious.
- Comments should explain why the code is designed this way, not just what the code does.

## Review Checklist
- [ ] Player state is explicitly managed through an FSM.
- [ ] Transition conditions and authority ownership are clear.
- [ ] No hidden scene dependency has been introduced.
- [ ] No avoidable per-frame allocation has been added to hot paths.
- [ ] Prefab and serialized references are preserved.
- [ ] Host / client / remote observer behavior has been considered.
- [ ] Reconnect and late-join state recovery has been considered.
- [ ] Tether presentation (visuals) is not being used as gameplay truth.
- [ ] Network traffic has not been increased unnecessarily.
- [ ] The change supports the current vertical slice priorities.

## When You Are Not Sure
- Prefer simpler host-authoritative behavior over clever but fragile prediction logic.
- Prefer simpler FSM structures over complex hybrid states.
- Prefer one finished gameplay loop over broad unfinished scope.
- Prefer local feature test scenes before integrating into shared scenes.
- Before introducing a new system, first check whether the issue can be solved by improving the existing state structure and separation of responsibilities.
- If the task is ambiguous, proceed with the most reasonable minimal assumptions and make those assumptions explicit in the final summary.
