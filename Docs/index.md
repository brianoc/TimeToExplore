---
okf_version: "0.2"
---
# Time to Explore — Design Bundle

A working design knowledge base for **Time to Explore**, a grounded science-fiction
solar-system game about flying a real ship through real distances.

The bundle is organised so a reader (human or agent) can start with the vision,
then the simulation rules, then the world and the implementation. Every concept
is a normal Markdown file with YAML frontmatter; links are absolute
bundle-relative paths that stay valid when a document moves.

# Every session

* [Working agreement](/working-agreement.md) — do all work in a linked worktree and keep `main` for merges and human testing; update the docs as changes happen; add tests for every new feature or piece of work; have every commit reviewed by a fresh-context reviewer before it exists; keep the live handoff current while a plan is in progress and clear it when done; publish `main` only once the person confirms the result; finish with screenshots, or a short video when motion matters, in the chat.

# Start here

* [Game vision](/vision/game-vision.md) — the fantasy, the loop, and what the player actually does.
* [Design pillars](/vision/design-pillars.md) — the six rules that settle design arguments.
* [Flight model](/simulation/flight-model.md) — 10 m/s², brachistochrone travel, the delta-v economy, and the first-pass fuel readout.
* [Glossary](/glossary.md) — the shared words: the route families and the family the profile belongs to, the one orbit camera, the thrust and manoeuvre vocabulary, and the arrival geometry.

# Vision

* [Game vision](/vision/game-vision.md) — the player fantasy, core loop, and scope of Time to Explore.
* [Design pillars](/vision/design-pillars.md) — the six rules that settle design arguments for Time to Explore.
* [Ship and story](/vision/ship-and-story.md) — high-level direction: a rags-to-riches story with ship upgrades, a cheap thrown-together ship, and a starting system around Saturn.

# Simulation

* [Orbital mechanics](/simulation/orbital-mechanics.md) — Keplerian ephemerides, frames, and station Lagrange points.
* [Time and scale](/simulation/time-and-scale.md) — units, epoch, time acceleration, and the precision budget.
* [Flight model](/simulation/flight-model.md) — the 10 m/s² torch drive, travel times, the burn–coast–burn profile, and the delta-v economy.
* [Navigation and arrival](/simulation/navigation-and-arrival.md) — how the player plans an intercept, arrives in orbit at a planet or at a station's hold point, and why docking is a later phase.
* [Burn–coast–burn trips](/simulation/burn-coast-burn.md) — the shipped burn-hard, coast-fast profile: brake into a planet's orbit or match a station's hold point, with its short escape departure, the true floor and trip-time window, the Lambert solver, and the four arc ingredients it mixes.
* [The powered route and the sprint](/simulation/powered-route.md) — the measurement builders behind the removed Powered and Sprint rows: the powered transfer at a fixed trip time and the sprint at the nav minimum, the reused departure and capture chain, the measured numbers, and the 200 d and 1 g limits.
* [The spiral departure](/simulation/spiral-departure.md) — the second departure model for a giant whose gravity exceeds the drive: a prograde burn to the split's specific energy, then a conic coast to the 1.02 x SOI handover, the Auto and forced selection rules, measured numbers, and limits.
* [The powered climb](/simulation/powered-climb.md) — superseded on the refusal path: the historical record of the burn-to-ceiling climb the spiral replaced, and why the ballistic break cannot fly a giant.
* [Full-field burns and the powered-leg floor](/simulation/powered-leg-floor.md) — why a fixed burn integrates the summed field, where it hands over to the shaped ends, and why the capture's entry speed becomes an output instead of a planted 5 km/s.

# World

* [The Sol system](/world/solar-system.md) — the starting system, its scale, its contents, and the data behind it.
* [Initial catalogue](/world/initial-catalogue.md) — the planets and major moons shipped in the first playable.
* [Asteroid catalogue](/world/asteroid-catalogue.md) — the 100 largest main-belt asteroids, with diameters and elements.
* [Lagrange stations](/world/lagrange-stations.md) — the six starting stations and why they sit where they do.
* [Trade](/world/trade.md) — commodities and markets as data, a volume-limited hold, label-only prices, and trading only on arrival.

# Technical

* [Architecture](/technical/architecture.md) — how the Unity prototype is structured, from catalogue load to render frame.
* [Ship parts](/technical/ship-parts.md) — the procedural truss, cargo crate, tank, and drive kit, its UVs and generated textures, the preview scene, and the review captures.
* [Input](/technical/input.md) — the input map, the Input System seam and uGUI input module, why Active Input Handling is New only, and the mouse and wheel rules.
* [The flight session](/technical/flight-session.md) — plot a route, press Begin, watch the ship fly: ship ownership, the warp cap, the trajectory line, and the flight panel.
* [Planning performance](/technical/planning-performance.md) — the two-tier model: a fast search-only gravity field in front of the unchanged full-field plan and flight, the 5% thrust screen, the floor and retimed-plan caches, and the latest-wins background planner (retimes and route plans).
* [Unity 7 CoreCLR upgrade](/technical/unity-7-coreclr.md) — the alpha 22 upgrade, what it broke, and how the route planner runs on Mono, the CoreCLR Editor, a CoreCLR player, and a plain .NET 10 Release harness.
* [Selection and camera focus](/technical/selection-and-camera.md) — the opening Earth–Moon shot, click a body for its details, then plot a route or jump to it, and how the one orbit camera zooms, frames, and returns home.
* [Planet icons](/technical/planet-icons.md) — the brass medallion on every planet, the shared ring and per-body portrait, and the albedo-map renderer that keeps the set reproducible.
* [The system map (removed)](/technical/system-map.md) — a historical record of the top-down comparison layer removed on 2026-11-21; the current camera is in Selection and camera focus.
* [Testing and verification](/technical/testing.md) — the check suite, how to pick the narrowest gate, the EditMode and PlayMode test matrices, and numerical reference values.
* [Driving the Editor from the CLI](/technical/editor-automation.md) — the Pipeline package and the `unity` CLI: reading the open Editor's state, the edit and recompile loop, and the second instance a `check.sh` run adds.
* [Working in a worktree](/technical/worktrees.md) — one agent, one branch, one worktree; setup, verification, merge hotspots, and cleanup.
* [Code review](/technical/code-review.md) — every commit carries a review from a fresh-context reviewer before it exists: the loop, the reviewer's brief, the dispositions, the `Review:` line, and the hook that enforces it.
* [Data schema](/technical/data-schema.md) — the catalogue format, units, and generation pipeline.
* [Planet appearance](/technical/planet-appearance.md) — the albedo maps, their import settings and attribution, the detail gates that swap a flat marker for the map and the rim-glow atmosphere shell, and why scattering waits.
* [Rendering at solar scale](/technical/rendering-scale.md) — ship-relative rendering, camera range, and marker sizing.
* [The sky](/technical/sky.md) — the baked Milky Way band, the procedural stars, the real bright stars behind the constellations, and the galactic frame.

# Production

* [Roadmap](/production/roadmap.md) — what exists now, what comes next, and the risks.
* [Route options plan](/production/route-options-plan.md) — the phased plan for refusal-gated transfers, a second burn that can accelerate, a geometry seed, a prograde long-way branch, a time-aware Jupiter departure, and a player route choice.
* [Spiral departure and the powered route](/production/spiral-route-plan.md) — the phased plan for the prograde spiral departure, the brachistochrone-with-coast row, and the table of flight times and delta-v against today's plans.

# Decisions

* [ADR-001: Keplerian on-rails orbits](/decisions/adr-001-keplerian-orbits.md) — two-body propagation instead of N-body integration.
* [ADR-002: Double precision and ship-relative rendering](/decisions/adr-002-double-precision.md) — simulate in double-precision metres and render in a ship-relative frame.
* [ADR-003: Render scale and minimum apparent size](/decisions/adr-003-render-scale.md) — 1 Unity unit = 1,000 km, with tiny bodies clamped to a few pixels.
* [ADR-004: 10 m/s² as the default torch acceleration](/decisions/adr-004-torch-acceleration.md) — keep one Earth gravity and make delta-v the scarce resource.
* [ADR-005: continuous gravity for the ship](/decisions/adr-005-continuous-gravity.md) — summed point-mass field over the on-rails world, and an always-integrated ship.
* [ADR-006: quintic reference arcs for Go To](/decisions/adr-006-quintic-plan.md) — escape, cruise, and capture arcs matched in position, velocity, and acceleration.
* [ADR-007: one owner for the ship, and an automatic warp cap](/decisions/adr-007-flight-director.md) — the flight session owns the ship; warp drops by clearance, local dynamics, and the next plan event. (The warp cap is superseded by ADR-027.)
* [ADR-008: an orbit camera around the ship](/decisions/adr-008-orbit-camera.md) — keep the ship at the render origin, orbit the camera, and size the plan line from the camera distance.
* [ADR-009: a blended system map that looks at ship + pan](/decisions/adr-009-map-camera-pan.md) — superseded: one zoom blended the orbit camera to a top-down map, removed by ADR-018.
* [ADR-010: Universal Render Pipeline for the prototype](/decisions/adr-010-urp-rendering.md) — move to URP 17.3.0 with three minimal runtime shaders and a deliberately cheap forward renderer.
* [ADR-011: The Input System behind one seam](/decisions/adr-011-input-system.md) — `com.unity.inputsystem` 1.20.1, device polling through `PlayerControls`, and Active Input Handling **Both** because the HUD was IMGUI. (Superseded in part by ADR-013.)
* [ADR-012: An assembly layout that enforces the layering](/decisions/adr-012-assembly-layout.md) — Core, Simulation, and Presentation runtime assemblies plus Editor and test assemblies, with the dependency direction checked by `AssemblyLayoutTests`.
* [ADR-013: A runtime uGUI HUD, and Input System New only](/decisions/adr-013-ugui-hud.md) — replace IMGUI with a code-built uGUI canvas, give uGUI an `InputSystemUIInputModule`, and drop the legacy backend.
* [ADR-014: Transfer conics and the Oberth capture](/decisions/adr-014-keplerian-coast.md) — universal-variable propagation, a true-anomaly-parameterised coast, and an impulsive periapsis capture that parks lower and cheaper.
* [ADR-015: Fixed-thrust burns and the hybrid capture](/decisions/adr-015-fixed-thrust-burns.md) — fly one long capture burn at a player-set level, trim its end state with an impulse for exactness, and keep the conic parking radius instead of raising it for the finite-burn loss.
* [ADR-016: Show what a journey costs in fuel, without a tank](/decisions/adr-016-fuel-readout.md) — charge the plan's delta-v through the rocket equation at 10,000 km/s and print the propellant, while the tank stays unlimited and mass constant.
* [ADR-017: Zoom toward the pointer, and Space to go home](/decisions/adr-017-cursor-zoom-and-home.md) — anchor the wheel zoom to the point under the pointer with the look-at offset, and ease the view back to the ship in one second.
* [ADR-018: one orbit camera, no system map](/decisions/adr-018-one-orbit-camera.md) — remove the top-down map and its comparison scene, keep one 2,000 km–12 billion km orbit camera, and capture the framing distance once.
* [ADR-019: station calls and the departure break](/decisions/adr-019-station-calls-and-departure.md) — a station call is a point-target rendezvous ending 500 m astern on a hold point with no capture chain or docking, and a go-to departure is a short prograde escape break and a ballistic climb, never a share of the trip time.
* [ADR-020: trade data, cargo, and the first-pass market](/decisions/adr-020-trade-catalogue.md) — commodities and markets in a separate JSON behind a loader, integer units limited by volume, prices as labels, and trading gated on arrival rather than a new proximity test.
* [ADR-021: Linear colour space, and one conversion boundary](/decisions/adr-021-linear-colour-space.md) — move from Gamma to Linear, keep every authored colour in sRGB, convert once where it enters a shader, and re-tune only the maths that was nonlinear.
* [ADR-022: the departure climb split and the 3×-floor trip window](/decisions/adr-022-departure-split.md) — the escape conic's excess is chosen once per build by a rank-only Lambert cost and is on by default; the burn-only crossing keeps the minimum-energy climb and is dominated; the trip window stays three times the split-aware floor.
* [ADR-023: the station departure split](/decisions/adr-023-station-departure-split.md) — a station with a departure body takes the same excess-speed choice, entered at the hold state with no capture chain; the floor is faster and costlier, fixed durations are cheaper, and the window stays three times the floor.
* [ADR-024: planet appearance, gated detail and a rim-shell atmosphere](/decisions/adr-024-planet-appearance.md) — detail opens on the true angular radius, albedo maps replace the tint at arrival, a real-height additive rim stands in for scattering, and ray-marching and rings are deferred.
* [ADR-025: the full-blast minimum-time route](/decisions/adr-025-full-blast-route.md) — the nav minimum is the fastest zero-coast crossing, ranked on a five-point escape-excess grid scaled by the square root of the burn level; the trip window keeps its slow end at three times the coast floor.
* [ADR-026: the trip window probes the coast profile](/decisions/adr-026-window-probes-the-coast-profile.md) — the window's cap and bisection probes ask the coast profile directly, so a refused probe no longer pays the short-coast rescue; the window ends are unchanged and the reverse-route first plot falls from tens of seconds to a few.
* [ADR-027: continuous flight warp and the chase camera](/decisions/adr-027-continuous-warp-and-chase-camera.md) — a flight's warp is a continuous real-time curve that holds near 1x at both ends and is paced by the plan's duration; the camera takes a fixed chase angle behind, above, and to one side of the route and pulls back as the warp rises.
* [ADR-028: planet medallions as generated PNG sprites](/decisions/adr-028-planet-icon-medallions.md) — the Sun and the planets wear a fixed-size gold medallion at every distance, from one shared ring sprite and a per-body disc, drawn in Python and rasterised to PNG. (The art is superseded by ADR-029.)
* [ADR-029: planet portraits from the real albedo maps](/decisions/adr-029-planet-icon-portraits.md) — each portrait is a lit sphere rendered from the game's own albedo map and gently posterised, and the ring is a procedural brass shader rather than an SVG stroke.
* [ADR-030: the powered climb for a giant-planet departure](/decisions/adr-030-powered-climb.md) — superseded in part by ADR-031: Jupiter's conic parking orbit sits in twice the 1 g drive's gravity, so the ballistic break can never cross; the climb was the historical answer, and Phase 1's spiral replaced it and removed the 1 g gate.
* [ADR-031: the spiral departure, the powered route, and the sprint](/decisions/adr-031-spiral-and-powered-route.md) — the spiral replaces the burn-to-ceiling climb on the `Thrust` refusal, the 1 g gate goes and 23 cells are re-baselined, Powered and Sprint become comparison rows, and the 112-row flight-time and delta-v table is the acceptance evidence; superseded in part by ADR-032, which removes the two rows.
* [ADR-032: the departure choice](/decisions/adr-032-departure-choice.md) — the route list becomes Ballistic / Spiral / Next window; `Auto` is the default, a click forces a departure at the trip time on screen, a second click clears it, and the Powered and Sprint rows go while their builders stay as the measurement family.
