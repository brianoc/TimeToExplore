---
type: Design Document
title: Ship and story
description: High-level direction — a rags-to-riches story with ship upgrades, a cheap thrown-together ship, and a starting system around Saturn.
tags: [vision, story, ship, progression]
status: draft
generated: { by: opencode/deepseek-v4.1-flash, at: 2026-11-28T00:00:00Z }
---

# Ship and story

A short, high-level direction. No numbers. It sits on top of the
[game vision](/vision/game-vision.md) and breaks no
[design pillar](/vision/design-pillars.md); it adds story and ship progression.
The story and upgrade systems are not implemented yet. The first ship-part
meshes exist as a procedural kit for review: [Ship parts](/technical/ship-parts.md).

## Story: rags to riches

The player starts poor. They own a cheap ship, run short local routes, earn,
and invest what they earn. Each upgrade opens routes the old ship could not
reach. The arc is **rags to riches**: cheap start, steady income, better ship,
bigger map.

This matches the existing loop — **contract → plan → burn/coast → arrive →
dock → deliver → refuel → contract** — and pillar 2's recorded progression:
*"the map opens up as fuel infrastructure improves."* What is new is the story
reading and the **ship upgrade** path. No story system or currency exists yet;
nothing here contradicts [ADR-004](/decisions/adr-004-torch-acceleration.md) or
[ADR-016](/decisions/adr-016-fuel-readout.md).

**Cost pressure drives upgrades.** A slow trip costs less propellant but burns
life support — food, oxygen, water, air, rest, crew morale. Fuel capacity,
life support, and speed all have a price. Earning your way up pays for a
better drive and better support. Consumables are a separate mechanic; they are
not yet simulated.

## Starting system: Saturn

The story starts **around Saturn**, among its moons. The opening game is local
moon-hopping with a poor ship. Upgrading lets the player leave the system and
reach the rest of the solar system.

Nothing physical forbids it. Honestly noted: the current prototype is testing
scaffolding and starts at Gateway, and the recorded progression order reaches
Saturn later; this is story direction, not a physics change, and it changes no
pillar. Saturn-moon markets would be added as data; none exist yet. (For
context only, not part of this record: recorded stations inside or near Saturn
include [Titan Reach](/world/lagrange-stations.md).)

## The ship: cheap and thrown-together

The starter ship is **cheap to build and thrown together**. A small crew, a
minimal structure, nothing extra. (Read as "cheap and thrown together"; the
note says nothing about who it was thrown to.)

Concretely, and none of this breaks a pillar:

- **Cheap to build.** Small and light. Structure is **triangle-girder truss**;
  cheap construction, no habitat. Real in vacuum; the game has no aerodynamics
  and checks no structure.
- **Never touches atmosphere.** Vacuum-only. No launch, no entry, no landing;
  no aerodynamics. (Optional aerobraking exists in the recorded design but is
  not required.)
- **Long and thin.** Small crew compartment; little hold.
- **Crew at the opposite end from the drive.** Under thrust, felt gravity
  pulls toward the drive; structure sits between crew and exhaust; coasting is
  microgravity. No artificial gravity
  ([game vision](/vision/game-vision.md), [solar system](/world/solar-system.md)).
- **Torch drive.** Pillar 5's compact fusion torch; **not an ion drive**.
- **Rubbish starter drive.** A weaker torch on a cheap ship: lower maximum
  acceleration, slower trips. Weak drive costs time and reach, not extra
  fuel. The recorded drive strength is a data value; nothing pillar-breaking.
- **Small hold.** Cargo is volume-limited ([trade](/world/trade.md)); upgrades
  add space.

## Ship upgrades

Upgrades are part of progression. High-level kinds; no mechanic or numbers:

- **Drive:** a stronger torch — higher acceleration, faster trips, better
  margin and reach.
- **Propellant / range:** more fuel and better range. Fuel economy is pillar
  2; recorded now as a readout; finite-tank mass effects are milestone 3.
- **Life support:** food, oxygen, water, recycling, crew rest — pays back the
  time cost of slow trips.
- **Cargo:** bigger hold; standardized cargo handling. Consumables and cargo
  ride along.
- **Structure / crew compartment:** a better-built hull after a cheap start.
  Cheapness first; quality bought later.

**Cheapness ≠ a weaker pillar.** A poor ship is cheap construction, little
fuel, small crew — not a second impossibility. Pillar 5's one big lie stays
the torch. A "rags-to-riches" ship upgrade changes class over time; it does
not change the physics.

## What this does not override

- Pillar 5's single lie (compact fusion torch; no artificial gravity; no
  radiators as a resource) — kept, not replaced by ion.
- Pillar 2's economy (Δv scarce; cheap trips cost time) — kept.
- The prototype's current testing start, recorded measured data, and v0.1
  scope ([game vision](/vision/game-vision.md), [roadmap](/production/roadmap.md)).
  This concept records **design direction**, not current implementation.
