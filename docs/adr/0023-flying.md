# ADR 0023: Flying

Status: accepted (0.7.0, issue #35). Section 1 "No new setting" is superseded by [ADR 0026](0026-reach-windows-switch.md) (0.8.0).

## Context
In Taskbar and windows mode a pet reaches a window top only by a hop (`ReachPlanner`, at most 0.85 of a jump's height), so most open windows are out of reach. The owner approved "build flying first" for the four pets with wings: the owl, the baby dragon, the duck and the goose. They should fly up to the top edge of an open window, rest or play there, and glide back down. The other twenty pets stay as they are. Nothing may fly while pets are hidden or paused or a full-screen app is up, and Calm activity, near-zero idle CPU and the safety rules must still hold.

What exists:
- `PetSimulation` (gravity, floors, one-way window tops in `World.Surfaces`, climbing) and `PetAgent` (phases, `StartNext` choosing a `BehaviorPlan`). Window tops come from `SurfaceGeometry.TopSegments`. That list leaves out minimized, cloaked, tool and shell windows and our own windows, uses DWM frame bounds and cuts out the parts covered by other windows. It is refreshed by the existing debounced enumeration (`PetInstance.RefreshPetSurfaces`).
- Losing the window under a pet is already handled. A pet standing on a window top that closes, moves or is covered gets a debounced `FellOff` (`ApplySupportPolicy`). The primary pet rides a window that is moved (`OnRiddenMoved`). Win+D gets the 180 ms SnapGlide.
- `WindowRest.Pick` / `WindowRest.StillHolds` (ADR 0011, Whole desktop) already pick a free spot on a visible top. A spot must sit in the pet's own work area with the whole sprite inside it, which rules out maximized windows and tops just under the screen top. It must be within 900 art px and must not overlap another pet's claim.
- `SpeciesTraits` (ADR 0006) holds each species' habits. Custom skins are `HouseGuest.Other` (neutral traits).
- Frozen (hide, panic hide, pause, full screen, lock, tray restart) goes through `PetAgent.SetFrozen`, which clears every reaction and freezes the simulation.
- The built-in packs have 153 frames each (the limit is 384). Animation names outside `ActionNames` (like `cling`) resolve through `AnimationChains.For` only.

## Decision

### 1. Who flies
- `SpeciesTraits` gets `double Fly = 0`. Owl 1.0, Dragon 1.0, Duck 0.7, Goose 0.7. Every other species, `Neutral` and `Other` (custom skins) keep 0. A pet can fly when `Traits.Fly > 0` (`PetAgent.CanFly`).
- Custom skins never fly, even when their manifest has a `fly` strip. There is no manifest flag (left out, see below).
- ~~No new setting.~~ Superseded by [ADR 0026](0026-reach-windows-switch.md): Settings, Behavior, **Pets go up onto windows** (on by default) turns flying off and on. Flying is otherwise part of these species' habits, like climbing.

### 2. Simulation: one goal-directed flight state
New in `PetSimulation` (new file `PetSimulation.Flight.cs`, Platform mode only):
- `MotionState.Flying`, appended to the enum. `SimEvents.FlightArrived = 512`.
- `bool BeginFlight(double goalCx, double goalFeetY, double speedArt)`. It is refused in FreeRoam, while Held or Frozen, or for input that is not finite. It works from Grounded or Airborne. It sets `State = Flying`, `Thrown = false`, `Wall = null`, clears the walk intent, and stores the goal and `speed = speedArt * SpeedScale`.
- `FlyStep(h)` runs in `Step`'s switch (`case MotionState.Flying`). There is no gravity and no floor or window-top collision, so the pet passes up through a window top from below and down past one. It moves straight toward the goal at `speed * Scale` and sets `Vx`/`Vy` to that velocity.
  - If the next body rect is not covered by the work-area union (`BodyCovered`), it does not move. It ends the flight: `State = Airborne`, `Vx = Vy = 0`, `HitWall`.
  - On arrival (remaining distance at most one step) it snaps to the goal, sets `Vx = Vy = 0` and `FlightArrived`, then `State = SupportFloor() is not null ? Grounded : Airborne`.
- `void EndFlight()` sets Flying to Airborne with zero velocity. `(double Cx, double FeetY)? FlightGoal` (null when not flying) and `void RetargetFlight(cx, feetY)` round out the API.
- `Place`, `BeginHold`, `Release`, `Jump`, `BeginClimb`, `Freeze`, `SetMode` and `EndClimb` drop the goal, like they reset `_jumpFlight` (`Jump` is refused unless Grounded, so it cannot interrupt a flight). `Translate` stays Grounded-only, so a flying pet is never carried by a window. `SetScale` keeps the goal, because it is in physical px.
- `SupportSurfaceId` is already null when the pet is not Grounded. Nothing else in the platformer changes.

### 3. Agent: two phases
`AgentPhase` gets `FlyUp` and `GlideDown`, appended. Do not call them "gliding": `PetInstance._gliding` is the unrelated SnapGlide. Both run on `MotionState.Flying`. The new file is `PetAgent.Flight.cs`.
- `IsMoving` includes both, so the loop runs at the motion rate only while airborne. `SaveRequested` excludes both. `UntilBehaviourEnd` is null for both.
- Neither is in `CanReact`, `CanInterrupt`, `CanPlay`, `ToyCanStart` or `BeginCursorPrank`'s phase lists, and the pet is not Grounded. So clicks (`Stun`, `Annoy`, `Dodge`), naps, food or house requests, visits, toys, pet play and the cursor prank all wait or refuse until it lands. This comes free from the existing lists. Tests pin it.
- `Tick` switch: `case FlyUp: TickFlyUp(r)` and `case GlideDown: TickGlideDown(r)`.
- `Cancel()`, the App's plain-click path, returns early in `FlyUp` and `GlideDown`; without this a click would abort the flight.
- `ClearReactions()` clears the flight bookkeeping but not the simulation state, which is what `Hold`, `SetFrozen`, `Place` and `Release` do already.

States and transitions (Taskbar and windows mode):

```
Floor (Grounded, SupportSurfaceId null)
  --StartNext: Walk plan + flight roll + perch found-->  FlyUp  (anim "fly")
FlyUp --FlightArrived & Grounded on the top-->            Perched rest (ordinary rest, then normal choices on that top)
FlyUp --arrived but nothing holds / perch lost on refresh / FlightMaxSeconds--> GlideDown
FlyUp --HitWall (left the union)-->                       Falling (normal gravity, no glide)
Perched --StartNext with now >= perchUntil, or food/house/bowl request pending--> GlideDown (anim "glide")
Perched --walks or is pushed off the edge, window closes/moves/covered (FellOff)--> Falling -> GlideDown
Perched --jump that drops > 1 body below its takeoff--> GlideDown
GlideDown --FlightArrived & Grounded-->                   Stunned "land" (or "idle" when expressive is off or in FreeRoam), then StartNext
GlideDown --HitWall / no floor / FlightMaxSeconds-->      Falling (normal gravity, glide blocked until it lands)
any --Hold--> Held;  --SetFrozen(true)--> Frozen;  --SetMovementMode--> as today
```

**The glide hook.** `EnterFalling()` is the single choke point. After its current body, a flyer starts `BeginGlideDown()` instead of a plain fall when all of these hold: `CanFly`, not FreeRoaming, not frozen, `_sim.State == Airborne`, not `_sim.Thrown`, not `_glideBlocked`. So every unthrown fall of a flyer becomes a glide: a dropped pet, a walk off an edge, a lost window top, a climb detach, and waking up in mid-air after a freeze. A thrown flyer tumbles, bounces and grabs walls exactly as today. `_glideBlocked` is set when a glide or flight ends without landing (HitWall, no floor, timeout). It is cleared on any landing (`TickFalling` reaching Grounded, `TickGlideDown` arrival) and by `Hold`. This keeps a failed glide from looping.

One exception: when a window top is less than half a sprite below the pet, it falls onto it normally instead of gliding past it. A fall that starts higher above a window glides past it to the floor.

### 4. When a flight starts, and how often
In `StartNext`, right after the plan is chosen and before the switch:

```
if (plan.Kind == Behavior.Walk && forced is null && TryBeginFlight()) return;
```

`TryBeginFlight` returns false without drawing from `_rng` unless all of these hold. Non-flyers therefore draw exactly the same random numbers as before, and their seeded tests are unchanged.
- `CanFly`, Platform mode, `FlightsAllowed` (see §8), not `_settled`, not `_restOnly`, not frozen.
- Grounded on a work-area floor (`SupportSurfaceId is null`). A flight never starts from a window top.
- `_now >= _nextFlightAt`.
- `Activity == None`. No request is pending: no `_homeNapSeconds > 0`, no food while `AnswersFood`, no `_bowlSpot`, no `_visitSpot`. No prank or toy stage.
- `WindowRestTakenByOthers` is wired (it is reused for claims).

Then it rolls `_rng.NextDouble() < Clamp(FlightChance * Traits.Fly * (_bias?.JumpMultiplier ?? 1), 0, 0.5)` with `FlightChance = 0.25`. Using the jump multiplier means Calm (×0.3), tiredness and the other needs make flights rarer, and Chaotic makes them more common, with no new setting.

On success it picks a perch (§5). It sets `_nextFlightAt = _now + FlightGapSeconds` (240 s; the first flight comes no sooner than `FirstFlightDelaySeconds` = 60 s after the agent is created). It then calls `_sim.BeginFlight(spot, FlyUpSpeedArt = 120)`, sets `FlyUp`, `SetAnim("fly")`, faces the goal (keeps the facing when |dx| < 1) and sets `_flightEnd = _now + FlightMaxSeconds` (15 s).

Rough rate on Normal: walks are about a quarter of the choices, and the rolls and the gap give one flight every 4 to 6 minutes when a suitable window is open. It is less on Calm and less by day for the owl, which sleeps by day.

### 5. Choosing a landing spot
Reuse `WindowRest.Pick` with one new optional parameter: `double minRisePx = double.NegativeInfinity` (an `excludeWindowId` filter was planned too, but flights start from a floor only, so nothing would pass it). It is applied in the candidate filter before any random draw, so Whole desktop calls are unchanged. The flight call passes `minRisePx = MinFlyRiseArt (48) * scale`. Lower tops are the hop's job. What a spot must satisfy:
- **Hidden, minimized, cloaked or covered windows:** never candidates. The world's tops already leave them out, and only visible pieces count. The pick needs the whole body plus `EdgeMarginArt` on one visible piece at least `MinTopArt` (120 art px) wide.
- **Maximized or too high:** skipped by the work-area bounds check. The whole sprite standing there must be inside the pet's own work area, so a top at the work-area top, or one closer to the screen top than one sprite, is out. There is no upper limit on the rise beyond that.
- **Too far:** more than `MaxDistanceArt` (900 art px) away, or less than `FreeRoam.MinWanderArt` away.
- **Multi-monitor:** only the work area the pet is in (`FreeRoam.AreaFor`). A straight line between two points of one work-area rectangle never leaves the union, and `FlyStep`'s coverage check backs this up. A pet never flies to another monitor.
- **DPI:** everything is in physical px. Speeds and distances are in art px times the pet's current `Scale`, as for walking. Mixed DPI does not matter because the flight never crosses monitors.
- **Claims:** a spot overlapping another pet's claim is skipped. `PetAgent.PerchClaim` is the spot while flying up to it, and while Grounded within `WindowRest.HoldTolPx` of it on that window during the perch. The controller's `WindowRestClaimsBesides` adds `PerchClaim` next to `WindowRestClaim`.

### 6. On the perch
On arrival (`FlightArrived` with Grounded): `_perch = spot`, `_perchUntil = _now + U(PerchMinSeconds = 30, PerchMaxSeconds = 90)`, `PerchCount++`, `_save = true`, then `EnterOrdinaryRest()` (idle, sit or sleep of the usual length).

After that the pet makes its normal choices on the top: walk along it, sit, sleep, fidget, look, and hop to a higher top if one is in reach. Walls are never offered on a window top (D-08), and flights are not either. This is what "play there" means.

At `StartNext`, if `_perch` is set, the pet stands on a window top (`SupportSurfaceId != null`) and `_now >= _perchUntil`, it glides down (§7) instead of choosing. `Tick` also ends the perch early: if `_perch` is set and the pet is Resting with `Activity == None` while food is offered (`AnswersFood`), a house request is pending or `_bowlSpot` is set, it sets `_perchUntil = _restEnd = _now`. A hungry or called pet does not sit stuck up there until the house request expires.

The perch is cleared by any landing on a work-area floor, by Hold, by `SetFrozen`, by `SetMovementMode`, and when `SupportSurfaceId` is null at `StartNext`.

The window under a perched pet needs no new code. A move, resize, close, minimize or cover gives the existing debounced `FellOff`, then `EnterFalling`, then a glide. The primary pet still rides a moved window (`OnRiddenMoved`), as today. Win+D still gets SnapGlide.

### 7. Gliding down
`BeginGlideDown()` (also the start of every unthrown fall of a flyer):
- Direction: the facing. If the room on that side inside the current work-area bounds is less than half the wanted run, use the other side when it has more room.
- `drop = FloorBelow(x, FeetY) - FeetY`. The run is `Clamp(0.6 * drop, 40 art, 360 art)`. The goal is x clamped into `FreeBounds` (MinCx..MaxCx) and `feetY = World.FloorBelow(goalX, FeetY, tol)`. Only the work-area floor counts: lower window tops are passed, not landed on. The exception is a non-thrown `Release` by the user, which aims at the first surface below the pet (window top or floor), so a pet can still be put on a window. If that window goes away, the glide continues to what is below.
- If there is no floor, or `drop < SizePx / 2`, it stays in Falling (normal gravity). A tiny drop does not need a glide.
- Otherwise: `_sim.BeginFlight(goal, GlideSpeedArt = 80)`, `GlideDown`, `SetAnim("glide")`, face the goal, `_flightEnd = _now + FlightMaxSeconds`.
- `TickGlideDown`, on Grounded: like `TickFalling`'s landing (`StunSeconds`, `_noSleepUntil`, `_save`, "land" or "idle"), then clear `_perch` and `_glideBlocked`. On Airborne (HitWall): `_glideBlocked = true`, then `EnterFalling()`. On timeout: `EndFlight()`, blocked, `EnterFalling()`.
- A perched pet's jump, toy pounce or prank jump: in `TickJumping` and the toy and prank stages, a flyer whose `Vy > 0` and whose feet are more than `SizePx` below the feet line it jumped from calls `BeginGlideDown()`. This needs `_jumpFromFeetY`, recorded wherever the agent calls `_sim.Jump`. A bird does not plummet off a window top.

### 8. The window changing mid-flight, and the other features
- **Window moved, resized, closed or covered while flying up.** `PetInstance.RefreshPetSurfaces` calls a new `_agent.RevalidateFlight()` after `RevalidateWindowRest()`. This is the existing debounced refresh: no new timer, wakeup or enumeration.
  - During `FlyUp`: if `WindowRest.StillHolds(spot)` holds, nothing changes. Otherwise, if a visible top piece of the same window id still holds the body at `x' = Clamp(goalX, piece.X0 + half + margin, piece.X1 - half - margin)`, and the new spot is inside the pet's work-area bounds, the flight is retargeted there (`RetargetFlight`) and the target spot is updated. If no piece holds it, `EndFlight()` and `EnterFalling()` start a glide from where the pet is.
  - During `GlideDown`: the floor below the goal x is recomputed. If it changed, retarget. If there is none, `EndFlight()`, blocked, `EnterFalling()`.
  - While a window is dragged, the pet keeps heading for the old spot until the drag's refresh. If it arrives with nothing under it, it is Airborne, and `TickFlyUp` glides down.
- **Grabbed mid-flight.** `Hold()` works from any phase (it clears the flight, then `BeginHold`). Let go slowly and the pet glides down. Thrown, it tumbles as today. The App's drag code needs no change.
- **Tray Pause** does not freeze the agent; it stops ticking it. A pet paused during `FlyUp` or `GlideDown` stays in mid-air, drawn with frame 0 of its current clip instead of the idle frame, and goes on when resumed.
- **Hidden, full screen, locked.** `SetFrozen(true)` clears the flight and freezes the simulation, so the pet hangs where it was, hidden. Unfreezing in mid-air gives `Reset`, then `EnterFalling`, then a glide. No flight starts while frozen, and frozen agents do not tick.
- **Chase and climbing chase.** A chase starts only when Grounded, so never mid-flight. Flying never chases the cursor. A perched pet chases with the existing hop route. The wall route is offered only from a floor (D-08), as today.
- **Cursor prank.** `BeginCursorPrank` needs Grounded, so it never takes a flying pet. Prank stages that fall (`CarryAir`) keep their own handling. If a prank ends in `EnterFalling`, the prank is cleared first and the glide rule applies like any unthrown fall.
- **Laser, ball and treat (toys).** `ToyReady` needs Grounded, so a flying pet joins once it lands. A perched pet cannot walk to a toy on another floor (`CanWalkToToy`) and keeps watching, as hop-on pets do today.
- **Pet play.** `CalmForPlay` and `PlayMoveTo` refuse flying pets. `PetController.PlayFree` also excludes `FlyUp`/`GlideDown` and perched pets (`a.Perched`), so a game never walks a pet off a window top.
- **Work-watching.** `RequestVisit` needs `CanPlay`, so it refuses flying pets. A perched pet is refused when the visit spot is not reachable from its top, which is the existing `CanReachProp`.
- **`FlightsAllowed`.** A new agent property set by the controller once per tick, next to `PetPlaySuppressed`, to `!ToysActive && !_prankInfo.NeedsFastTicks`. No flight starts while toys are out or a prank runs.

### 9. Whole desktop mode
There is no gravity, so there is no flight state and no gliding hook (`BeginFlight` is refused in FreeRoam). Window rests (ADR 0011) stay walks to the spot. The only change is how a flyer looks on two straight-line moves, the ordinary wander (`BeginFreeWander`) and the window-rest trip (`TryBeginWindowRestWalk`), not runs, chases, prop, play or toy moves:
- If the goal is more than one `SizePx` higher, it plays `fly` at `FlyUpSpeedArt`.
- If it is more than one `SizePx` lower, it plays `glide` at `GlideSpeedArt`.
- Otherwise it walks as today.

Arrival and claims are unchanged (`HeadingFor` compares goals, not speed). Switching modes mid-flight goes through the existing `SetMovementMode`: `Place`, then `Reset`. A flyer switched to Taskbar and windows while in mid-air glides down.

### 10. Clips and fallbacks
- ArtGen adds two strips to the owl, baby dragon, duck and goose packs only:
  - `fly`: 4 frames, 10 fps, loop. A wingbeat (up, level, down, level), the body level or tipped slightly forward, the feet tucked, eyes open.
  - `glide`: 2 frames, 4 fps, loop. Wings spread flat, a slight tip sway, the feet tucked.
- `PetPack.Strips`/`Generate` get an optional `extraStrips` list after the 32 cat strips. Packs without it are generated byte for byte as before.
- **Owl** uses its existing spread-wing `G.Near/Far`. **Duck** uses `Wing Out(angle)`. **Goose** uses `Open(angle, len)`.
- **Dragon**: add an optional spread-wing angle to `CrPose` (null means the folded wing `BodyMarks` draws today). Dragon overrides `Flavour("fly"/"glide")`, and `BodyMarks` reads the pose. The other nine rig pets must render byte for byte as before. ADR 0022's "does not fly" is superseded by this ADR.
- The four packs now have 34 animations, so `PackLimits.MaxAnimations` and `pack.schema.json`'s `maxProperties` go from 32 to 34.
- Frames go from 153 to 159 per pack, well under 384. Art must keep off the frame edges (the existing generator check).
- `fly` and `glide` are not added to `ActionNames` (no variants), like `cling`. `AnimationChains.For` gets:
  - `"fly"`: `fly` if declared, else `For(pack, "jump")`.
  - `"glide"`: `glide` if declared, else `fly` held on its first frame if declared, else `For(pack, "fall")`.

  That covers a broken decode and any pack that lacks the strips. Custom skins never fly (§1), so the fallback is only a safety net there.
- No new sounds.

### 11. Logging and privacy
`PerchCount` is logged as `INFO flight` by `PetInstance`, like `window rest`: a count only, with no window id, title or position. Nothing new is read from the desktop. The only window data is the tops the world already holds.

## Consequences
- Four pets can now reach almost any open window. A dropped owl, dragon, duck or goose glides down instead of dropping. A thrown one still tumbles. USAGE.md's "Release slowly: drops and falls" row needs a note.
- Idle CPU: no new timer, wakeup, hook or enumeration. The loop is active only during a flight or glide (at most 15 s each). A perch is an ordinary rest. Claims are asked for only on a successful roll.
- Safety: the pet never leaves the work-area union (`FlyStep` coverage check plus the airborne safety net). It never flies while frozen. Flights pause for toys and pranks. Nothing is logged beyond counts.
- Other species, custom skins, Shimeji packs and seeded tests of non-flyers behave exactly as before.
- Checked by automated tests only. Nobody has seen it on screen (the owner declines manual checks).

### Tests to add
Core (`tests/DesktopPet.Core.Tests`):
- `FlightSimulationTests`:
  - straight-line speed (scale and `SpeedScale`) with no gravity
  - up through a window top from below, and arrival Grounded on it (`FlightArrived`)
  - arrival with no support lands Airborne
  - leaving the union gives HitWall and Airborne
  - refused in FreeRoam and while Held or Frozen
  - Hold, Place, Freeze, Release, Jump, BeginClimb and SetMode each clear the flight
  - SetScale keeps the goal
- `WindowRestTests` additions:
  - `minRisePx` filtering
  - default arguments give the same spot as before for a fixed seed (golden)
  - covered, maximized, too-high and other-monitor tops are skipped for flights
- `PetAgentFlightTests`:
  - non-flyers never fly, and their plan sequence for a fixed seed equals today's
  - a flyer on the floor flies to a qualifying top, perches (`SupportSurfaceId` is that window, `PerchCount` 1), glides down after the perch, lands with `land` and does not fly again before `FlightGapSeconds`
  - no flight on a window top, in FreeRoam, in the gap, with `FlightsAllowed` false, settled, rest-only, frozen or with a pending request
  - each case of §8: window moved (retarget), window gone (glide), window gone under a perch (FellOff, then glide), timeout
  - Hold mid-flight, a slow release (glide) and a throw (normal fall, `thrown` anim)
  - SetFrozen in and out mid-air (glide)
  - a jump off the perch turns into a glide
  - a failed glide does not loop
  - a food offer while perched gives a glide, then the rush
  - `SaveRequested`, `UntilBehaviourEnd` and `View.Moving` during flight
  - `BeginCursorPrank`, `ToyReady`, `CalmForPlay`, `PlayMoveTo` and `RequestVisit` refuse a flying pet
- `FreeRoamTests` additions: a flyer's rising wander or window-rest trip plays `fly`, a falling one `glide`, a level one `walk`, and a non-flyer always `walk`.
- `AnimationFallbackTests`: the `fly` and `glide` chains (declared, missing, partial). `V1ChainGoldenTests` stay green unchanged.
- `SpeciesTraitsTests`: `Fly` > 0 exactly for Owl, Dragon, Duck and Goose.
- A wiring guard (in the style of `Phase15WiringGuardTests`):
  - `RefreshPetSurfaces` calls `RevalidateFlight`
  - the controller sets `FlightsAllowed`
  - `PlayFree` excludes flying and perched pets
  - the `flight` log line carries no id or position
  - no new timer type in the flight files
- `LoopPlannerTests`: a flying agent plans Active, and a perched resting one plans Idle.

ArtGen (`tests/DesktopPet.ArtGen.Tests`):
- `Checked_in_pack_matches_the_generator` stays green for all 24 packs: the four regenerated, the other twenty byte for byte unchanged.
- The four packs declare `fly` (4 frames) and `glide` (2 frames), keep off the frame edges and stay within the v2 budget.
- `BuiltInPetPackTests` and `ShippedPackTests` strip-set expectations are updated for the four packs.

### Files to touch
- Core:
  - `PetSimulation.cs` (enum, event, Step case, clears) and new `PetSimulation.Flight.cs`
  - `PetAgent.cs` (phases, Tick cases, `IsMoving`, `SaveRequested`, `EnterFalling` hook, `StartNext` roll and perch end, `TickJumping`, `ClearReactions`)
  - new `PetAgent.Flight.cs`
  - `PetAgent.FreeRoam.cs` and `PetAgent.WindowRest.cs` (Whole desktop clips)
  - `WindowRest.cs` (optional filters)
  - `SpeciesTraits.cs`
  - `Packs/AnimationChains.cs`
- App:
  - `PetInstance.Presentation.cs` (`RevalidateFlight`)
  - `PetInstance.cs` (log line)
  - `PetController.WindowRest.cs` (`PerchClaim`)
  - `PetController.PetPlay.cs` (`PlayFree`, `FlightsAllowed`)
- ArtGen:
  - `PetPreview.cs` (`PetPack` extra strips)
  - `OwlArt.cs`, `DuckArt.cs`, `GooseArt.cs`, `DragonArt.cs`, `CritterArt.cs` (optional pose field)
  - regenerated `assets/builtin-pack-{owl,dragon,duck,goose}/` (`fly.png`, `glide.png`, `pack.json`)
- Docs:
  - `docs/USAGE.md`: a "Flying" section under "Where your pet walks", plus the release row and the Whole desktop note
  - `CHANGELOG.md` at release

### Left out (for later, if wanted)
- Flying to the cursor, food, the house, toys or the laser, or to a peek window (work-watching still hops or sits below).
- Flying from one window top to another, or from a window top at all. Perching on another monitor.
- Following a window while it is dragged mid-flight (the pet re-aims only after the debounced refresh).
- Takeoff or flapping sounds. Hovering, circling, flocks, or play in the air.
- Flight for other species, custom skins or Shimeji packs (no manifest opt-in). No on/off setting.
- Gliding after a throw (thrown flyers tumble as today).
