# ADR 0028: Flyers peek from the top of your window

Status: accepted (0.8.0, slice 4 of the spec in issue #41, issue #45)

## Context
The "react to how you work" peek (`PeekPlanner`, `PetAgent.WorkWatch.cs`) offers a window's top edge as a spot first, then the surfaces below it. The agent only accepts a spot it can reach (`CanReachProp`, hop based, `ReachPlanner`). A window top above hop reach is therefore refused and the pet sits below and looks up, even if it is an owl, dragon, duck or goose that could fly there (ADR 0023). The switch "Pets go up onto windows" exists since ADR 0026.

## Decision
- A **flyer** (`Traits.Fly > 0`) standing on a work-area floor in Taskbar and windows mode, with `ReachWindows` on and `FlightsAllowed`, and with `WindowRestTakenByOthers` wired, also accepts a peek spot on a window's top edge when the hop cannot reach it. `RequestVisit` then starts a flight (`FlyUp`, the ADR 0023 machinery) instead of refusing. A hop that can reach the top is still used first, so nothing changes for low windows.
- The spot is checked by the new `WindowRest.Fit`, which applies the `WindowRest.Pick` / ADR 0023 section 5 rules to one given window with no random draw: not maximized or too close to the screen top (whole sprite inside the pet's work area), whole body on one visible top piece at least `MinTopArt` wide, same work area, at least `MinFlyRiseArt` above the pet, at most `MaxDistanceArt` away, not overlapping another pet's claim. x is moved inside the piece.
- The flight uses the existing perch claim (`PerchClaim`), `FlightMaxSeconds`, and `RevalidateFlight` (retarget when the window moves, glide when nothing can hold the pet). On arrival the pet perches for exactly the visit's sit (30 to 45 s, with glances) and sits there facing the window; afterwards the ordinary perch end glides it down. Cancelling the visit sends it down at once.
- The peek's own limits stay in the controller: one pet at a time (`Visiting` is true while flying up), a window at most once every 5 minutes, two peeks at least 2 minutes apart. The peek flight does not use or move `_nextFlightAt`.
- Fallbacks: switch off, a non-flyer, a pet not on a floor, an unwired agent, a spot that fails the rules, a claimed spot, or a flight that fails (moved window, timeout, switch turned off in flight) all end as today: the request is refused so the controller tries the next candidate (a spot below the window), or the flight turns into a glide-down.
- Non-flyers draw no new random numbers and take no new branches; `Fit` draws none.

## Consequences
- A flyer's peek now sits on the top edge of a high window instead of looking up from below.
- No change to `PeekPlanner` output, the controller, the settings or the claims wiring (the perch claim was already included).
- Tests: `FlyerPeekTests` (fly and peek, glide-down after, switch off, non-flyers, claims, rule failures, window moved and vanished mid-flight, switch turned off in flight, one request at a time, seeded non-flyer golden). No existing test changed. Tested only, not seen on screen.
