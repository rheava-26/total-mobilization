# The Futurist: five wonders for the Ledger

The President says we need more projects, and I agree, but a megaproject that is only a big building is a wasted slot. The test from the hard-SF shelf is simple: if I remove the wonder, does the civilization become a different civilization? Every paper below passes it. Each one is sublight and obeys its own physics. Each is commissioned once, grows by sections, and is visible from the minimap. **Housekeeping:** `registerProject` and `PROJECTS` do not exist in this checkout of `title.html` (the grep found none). I therefore write against the Ledger as the docket describes it (commit once, build sections, write society tag, stability-cap change, Fear term). I ground the hooks in what is real: `society(kind)` (line 4171), the `capPenalty` fold in the income tick (about line 8122), `registerInvestment` (line 7519), `enemyDome`/`spawnShieldDome` (line 7046), `doSkyfall` (line 6670) and the First Sight key hook (line 12489). Where I say "civic-cap field", that is the Ledger's cap write, not `G.stab`.

New society tags: I add **Radiant**, **Tempest**, **Ascendant**, **Arcology** and **Xenotech** as new `society()` palettes. None collide with Fortress (the Aegis) or the held names.

---

## 1. The Lattice Lens

**Pitch:** A planet-scale mirror array in orbit and a ground-side focusing lens that turns the sun into a continuous beam on whatever you point it at.

**What the player sees and does:** Press COMMISSION once. Each section is a Mirror Petal lifted to orbit, and you watch a pale ring of petals assemble overhead, one per section. A white-gold column of light, wide as a district, stands from the ring to the strike point. It auto-targets the densest enemy cluster in the lower bands.

**Mechanic and numbers:**
- Section cost 140 IC plus 1 Rocket Part each, 8 s build, uses 1 orbital lift.
- Each petal adds 18 beam DPS per second of dwell (a continuous laser, family `laser`). The beam retargets every 6 s.
- Beam reach: troposphere to mesosphere. It does nothing at night: output follows a day curve (full, then 40% at dusk). A Night Battery section (260 IC) banks the day and holds the output at 70% overnight.
- At 20 petals the beam melts armour: lasers heat hulls, so every kinetic hit into the beam's footprint takes the existing hot-hull multiplier (Matrix).
- Finished tag **Radiant** (gold-white sky). Stability cap +6 (people see the sun working for them). Fear term: +0.5 at 10 petals, +1.0 at 30. It scales with petals, no hard ceiling.

**Enemy answer:** Prism hulls already reflect lasers, so the fleet adds the **Occluder** (new): a cloud-seeding hull that lays a mirror-black aerosol sheet across the beam's footprint, cutting output by 70% for 20 s. It comes as a Fear investment (`registerInvestment`, axis `fam:laser`), one per 8 petals. The player's reply is more Lenses, aimed at different clusters, and the Smog Veil in the Desperation sheet interacts with it.

**Research gate and attachment:** Directed Energy plus Space Age. SCI-FI half: the Night Battery needs Superconductor Facility.

**Science:** Real orbital mirror concepts (soletta, Space Based Solar Power). Mirror light does not need a source: sunlight is free energy, which is why the beam scales with area, not with fuel. SCI-FI: the lens is a Fresnel-type focus a thousand km wide, and we pretend that diffraction is solved by the transmitted alien optics.

**Code hooks:** `society()` palettes (line 4171) for Radiant; `registerInvestment` (line 7519) for the Occluder; the lasers family exists in the Matrix damage path.

**Size:** M, TM1 (an auto-fire beam, a Ledger section counter and a day curve).

**Why it's fun:** a god-ray on the horizon that shreds the fleet at noon and goes silent at night, so you build the Night Battery.

---

## 2. The Tempest Spires

**Pitch:** A grid of weather-control spires that raise a standing storm band over your territory.

**What the player sees and does:** You place Spires (sections) at intervals. When two neighbours are within 900 px, thunderheads climb between them and rain lashes the ground. Lightning forks from the cloud base to enemy craft and, in a long wind line, the clouds bend toward the front.

**Mechanic and numbers:**
- Section: Spire, 110 IC, 70 MP, 6 s. It links to neighbours within 900 px. A covered span is a Storm Cell.
- Storm Cell effects: enemy air and re-entering craft in the troposphere and stratosphere take chain lightning, 40 damage per strike (family `plasma`, ignores the shield class), 3 strikes per second per cell, each chains to 3 more targets. Cells grow with volume: 10 spans = 10 times the strikes.
- Re-entry craft passing through a cell are 25% slower (heavy rain, turbulence). Enemy missiles lose 40% accuracy.
- Your own air is also buffeted, −15% speed. This is the real cost, not a cap: the spires cannot replace your fighters, only reshape the sky.
- Finished tag **Tempest** (deep slate-green sky with moving cloud bands). Stability cap +4 (stable harvest). Fear term: +0.8. Storm Cells also cut the Smog Veil range in half.

**Enemy answer:** the **Cloudburner** (new): an orbital heat-lance hull that clears a storm cell by flash-boiling it, and the fleet's re-entries then drop *through* the hole. One per 6 spans, in `registerInvestment` (axis `ground`). The enemy answer opens a window: the cell is gone, but the hull is exposed, in reach of lasers and AA for the first time in the band.

**Research gate and attachment:** Point Defense and Nanotech, with Directed Energy for the spire's ion array.

**Science:** real weather modification (cloud seeding, ionospheric heaters like HAARP). SCI-FI: the scale (a continent of coherent weather control) and the lightning-direction logic.

**Code hooks:** the altitude constants `TROPO_Y`/`STRATO_Y` bound the cell; the per-frame enemy loop in `updEnemies` takes the slow; `enemyDome` (line 7053) is the model for a persistent area effect.

**Size:** M, TM1.

**Why it's fun:** the sky changes colour, and every drop from orbit has to cross a thunderstorm you built.

---

## 3. The Weight (Gravity Well Lattice)

**Pitch:** Alien field science, transmitted to us, turned into hardware: pylons that deepen gravity inside their radius so that anything flying there sinks.

**What the player sees and does:** Each section is a Well Anchor, a black-glass pillar with a faint shimmering lens above it. Inside its radius the horizon warps and enemy flyers *drop*, one band lower per few anchors, down to where your guns reach.

**Mechanic and numbers:**
- Section: Well Anchor, 200 IC, 1 Heavy Alloy, 10 s. Radius 500 px. Needs power: 2 IC/s each, paid from income (never the bank).
- Field strength = anchors overlapping. At strength 3, flyers sink one altitude band. At 6, two. At 10, enemy air holds at the surface (it crashes: wingless aircraft take collision damage).
- Re-entry craft accelerate faster (more weight): your drop forecast shortens, so this is a double edge. Counter: plan the lattice over killing ground, not over your own aircraft.
- Your own heavy aircraft and space units are also pulled down 1 band at strength 6, but ground units, guns and railguns are fine: the Long Gun's arc is unaffected. You choose which areas get the field.
- Finished tag **Machine** (the existing palette, cold). Stability cap −3 (a world that feels heavy), but +12 army cap and 10% IC. This is a trade, not a cap on the player.
- Fear term: +1.2 (it is a strategic threat to the fleet's air). The Alarm Panel shows it.

**Enemy answer:** **Null Lances** (new): a stratospheric hull that carries a counter-field and a repulsor. Inside its 300 px bubble the Well is switched off. One per 4 anchors above 12. And the fleet shifts to landing and ground hulls (Basalt) because it cannot fly.

**Research gate and attachment:** Telekinesis (tractor beam) plus Antimatter. Marked SCI-FI.

**Science:** SCI-FI, plainly: the transmission describes spacetime-curvature engineering. The internal logic is that a field strong enough to matter is a power sink and requires exotic matter (Heavy Alloy as a stand-in), and it is symmetric, so it weighs on you too.

**Code hooks:** `updEnemies` altitude hold (`hold` field on each enemy, line 7073 shows the pattern) is where the altitude clamp reads the field; `doSkyfall` (line 6670) for the faster descent.

**Size:** L, TM2 (an altitude-modifying field is a new simulation hook).

**Why it's fun:** the first time a whole flight of bombers sinks into your guns like a stone.

---

## 4. The Halo Arcology

**Pitch:** A ring city: a vertical arch of habitat rings rising over your capital, a place where a nation lives in the sky.

**What the player sees and does:** Choose a city, commission the Halo. Each section is a Ring Segment stacked on the arch. The arch climbs from the skyline into the stratosphere, lit from inside, with a visible shuttle line running up the inside face.

**Mechanic and numbers:**
- Section: Ring Segment, 260 IC, 90 MP, 12 s, 600 HP. Each segment houses 400 people: +2 MP/s and +0.8 IC/s from the third segment on. Segments are cumulative: 30 segments is a very large number.
- Every 10 segments: the city's district HP is +15%, and the Siren Net evacuates into the ring (zero stability loss from bombardment of that city).
- Finished tag **Arcology** (warm white-blue skyline, towers visible against the sunset). Stability cap +10 (the single biggest in the Ledger), but the capital becomes the fleet's priority: it counts as one building, so a hit on any segment counts.
- Fear term: +0.4 at 10 segments, +1.5 at 40.
- Segments are real hulls: the arch has a hit rate, but each segment is cheap to rebuild with the Reconstruction Depot.

**Enemy answer:** **Decapitation Skyfall** at the Halo: the fleet's main drop switches to the capital's flank; an Annihilator parks overhead at 20 segments, charging a 6 s beam that cuts the arch at a joint (everything above falls as debris, spectacular and survivable if you built the lower segments first). The player's reply is the Aegis dome over it.

**Research gate and attachment:** Space Age plus Biotech (Housing and Gene Facility), Nanotech for the structure.

**Science:** the ring-world and arcology tradition (Lofstrom loops, Paolo Soleri, Bishop rings). The arch is a compressive structure; a real tower must be a catenary, so I keep it anchored on the capital, not floating.

**Code hooks:** the city and district structures (`damageDistrict`); `society()` for a new palette; the income tick at about line 8122 for MP/IC bonuses.

**Size:** M, TM1 (an arch is a drawn stack of cells over an existing city).

**Why it's fun:** your capital becomes a skyline you can watch grow, and a vertical target everyone can see.

---

## 5. The Rosetta Spire

**Pitch:** A listening and fabrication spire that decodes the enemy's own signals and builds copies of their weapons for you.

**What the player sees and does:** A hair-thin spire climbs into the stratosphere, wrapped in rotating antenna rings. Each section is another receiving ring. Once enough rings are up, a crystalline signal-light pulses on the horizon each time a fleet unit dies, and your army gets new Xeno models on its menu.

**Mechanic and numbers:**
- Section: Receiving Ring, 180 IC plus 20 influence (influence is spent once, on commission: this is the sink), 8 s.
- At 5, 15 and 30 rings, the Spire unlocks one captured weapon family: **Xeno-Lance** (a shield-bypassing beam on existing hulls, ×1.5 vs shield class), **Xeno-Plate** (+25% armour to existing units, as a retrofit), **Xeno-Drive** (+20% speed). Each is automatic for the whole army, one button.
- Every enemy kill within range feeds the Spire: 2 signal per kill, spent to deepen the unlocks (+1% per 500 signal), so it scales with volume with no upper cap.
- Finished tag **Xenotech** (a sickly violet cast and angular crystal skyline). Stability cap −5 (people distrust it), but IC +20%. The Regime events engine fires one event at 15 rings (embrace, quarantine, destroy).
- Fear term: +1.0, since the fleet reads this as a breach of its channel.

**Enemy answer:** **Jammers** and a **Scrub Wave**: the fleet's hulls begin self-destructing on death (a flash that denies salvage and signal, −50% signal per kill), and an Annihilator is sent to cut the Spire. The player counters by more rings, and by killing at range so the wrecks do not need salvage.

**Research gate and attachment:** Psionic Studies and Automation, Data Center.

**Science:** SCI-FI, but anchored in SETI: a decoding spire is a radio telescope plus a fabricator, and the internal logic is that the fleet's signals and wrecks contain the design.

**Code hooks:** the enemy kill path (salvage IC per kill is the existing place for per-kill hooks); `UPGRADES`/`effDef` for the retrofit; `registerInvestment` for the Scrub Wave.

**Size:** L, TM2 (retrofit tier needs a new family layer).

**Why it's fun:** your army slowly turns alien, and you are never sure it is a good idea.

---

## Hot take

Make the Ledger the *second tech tree*. Every finished megaproject should be a doorway: it changes the sky palette, and it unlocks a short list of buildings that only exist under that tag. The Radiant nation builds Night Batteries and Sun Rails; the Tempest nation builds Cloud Forges. Players then plan a civilization in three tags, not a loadout, and the fleet's Fear terms stack to match, so each tag has a named enemy and a distinct end-game.
