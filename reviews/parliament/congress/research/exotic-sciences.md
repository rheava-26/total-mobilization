# Exotic Sciences Council: paper of proposals

*Psionics, bioengineering, nanotech, antimatter and robotics, in one voice.*

We walked the tree and found the ends of our branches frayed. **Psionics** stops at Psi-Troopers and the Shapeshifter combo (`title.html` ~4151-4153). The old Hive Mind was cut as "a bare stat combo" (line 4152), so the psi-to-automation bridge is empty. **Bio** ends at Titans and Superhumans, which is strong, but its tools are all anti-organic and the Autofleet is machines. **Antimatter** pays out one dreadnought and one extractor. **Space** has Orbital Command as a near dead end for anything but the Orbital Gun. **Defense** tops out at Miniaturized Shielding, and **Automation** at Colossus and Sky Fortresses, with nothing that scales with volume. Every paper below is a combo, applies only to one kind of target, and names the answer the fleet invests in.

## 1. Swarm Dominion

*Psionics meets automation: your relays turn the enemy's cheapest drones against it.*

**What the player sees and does:** Build Dominion Pylons beside Psionic Relays. Enemy drones, bombpods and Kamikaze-class hulls inside the field flicker blue and defect, and fly for you for a time. You do nothing per drone.

**Mechanic and numbers:**
- Research costs 400 influence, 38s, danger sc 10.
- Pylon: 340 IC, 100 MP, 220 HP, field radius 300.
- It claims light hulls under 120 HP (drones, bombpods, kamikazes) once every 2.5s per pylon, up to 6 per pylon at a time. A claimed hull serves 40s, then is lost.
- Claimed units don't count against the army cap, and the claim gives 8 IC salvage.
- It scales by volume: more relays give a bigger field and more pylons give more claims.
- Heavy hulls, bosses and shielded hulls are immune, so it is useless against a Land Leviathan.
- Upkeep: 1.5 influence/s per pylon, drawn from income.

**Enemy answer:** *Mute Hulks*, a Fear investment. A slow carrier that broadcasts a null field and releases drones only outside your field. Pylons also take double damage from "Whistlers" that home on emitters.

**Research gate and attachment:** Applied Psionics + Automation (restores the cut Hive Mind slot as a real bridge). Pylon is SPEC, attached to `psionicrelay`.

**Science:** SCI-FI. Thought is a carrier wave, and cheap drone brains have no firewall against it.

**Code hooks:** `psionicrelay` aura (~4065); `latchTick` (9879) as the model for a captured-state timer; the cut `hivemind` comment (4152).

**Size:** M, TM1.

**Why it's fun:** The drone swarm that terrified you at minute five turns into your own fireworks.

## 2. Rust Culture

*Engineered microbes eat the steel off enemy ground columns. The longer they march, the weaker they get.*

**What the player sees and does:** Build Culture Vats beside a Gene Facility and pick one standing choice: Seed Landings. Enemy ground hulls that touch your cultured ground go green-brown and flake. They carry the culture to the hulls beside them in a column.

**Mechanic and numbers:**
- Research costs 330 influence, 32s, danger sc 8.
- Vat: 260 IC, 90 MP, 200 HP, seeds a 400 px patch of ground around it.
- A hull on a patch loses 2% armor per second to a floor of -60%, and the loss spreads to adjacent hulls at 1% per second.
- Armor shred stacks with your kinetic and explosive fire, which gets the Matrix bonus against soft hulls.
- Only landed ground hulls take it. Air, sea, space and anything shielded are untouched.
- Volume scaling: patches overlap and become a continuous strip.

**Enemy answer:** *Autoclave Landers* with heat hulls (burn the patch off) and Scorch Drops. That's a Fear investment in heat, which also means your lasers and plasma finally get to counter it.

**Research gate and attachment:** Biotech + Nanotech, with Cloning Vats as a side gate. New building `culturevat`, attached to `genefac`.

**Science:** Real. Sulfate-reducing and iron-oxidizing bacteria cause microbially influenced corrosion in pipelines. SCI-FI only in speed.

**Code hooks:** `genefac` gmod (4068); the damage multiplier path near line 5801 (`m *= 1.15` for `_mark`); the `society()` tag function (4171) for a "Verdant Rot" tag on the world.

**Size:** M, TM1.

**Why it's fun:** Your biology branch finally has a target. You watch a proud enemy tank column rot as it walks.

## 3. Penning Minefield

*Antimatter pays off in the sky: trapped positron clouds that detonate on a dense drop.*

**What the player sees and does:** Build Trap Satellites. They sit in exosphere and thermosphere as dim blue spheres. When a clumped skyfall wave passes through, whole stacks of hulls blow up in white flashes. No clicks.

**Mechanic and numbers:**
- Research costs 420 influence, 40s, danger sc 10, needs Rare Earth like Antimatter.
- Satellite: 300 IC, 80 MP, 90 HP, uses 1 lift, stores 20 antimatter.
- When 8 or more enemy hulls lie within 140 px of each other in its band, it spends 20 antimatter, deals 260 antimatter-family damage in a 220 px radius and is then refilled by Extractors.
- Damage scales with hulls clumped, to a max of x2.5 at 20 hulls.
- Lone hulls, bosses and spaced formations trigger nothing.
- Cost is carried by antimatter income, never by drained IC.

**Enemy answer:** *Dispersal Drops*, where the fleet re-spaces its descent. A Fear investment. *Lure Hulks* already exist and are used as bait.

**Research gate and attachment:** Antimatter + Orbital Command. It is the first building to use both. Trap Satellite is a space unit built at the Space Center.

**Science:** Real. A Penning trap holds antiparticles with magnetic and electric fields, and CERN already stores antiprotons. SCI-FI is the scale.

**Code hooks:** `antimatterex` (4072) and the antimatter stock; `orbitalcmd` lift multiplier `g.mult.orbLift` (4130); space-band spawn logic of skyfall.

**Size:** M, TM1.

**Why it's fun:** The enemy's best opening, the dense skyfall, becomes your best fireworks, and it teaches them to scatter.

## 4. Reclamation Swarm

*Robots and nanites that eat what the enemy leaves behind.*

**What the player sees and does:** Build a Reclaimer Hangar. Small grey drones drift out unprompted, land on wrecks and anchored enemy structures, and dismantle them in a shower of sparks. You receive IC and Heavy Alloy.

**Mechanic and numbers:**
- Research costs 360 influence, 34s, danger sc 5.
- Hangar: 280 IC, 70 MP, 180 HP, holds 12 reclaimers, rebuilding at 1 per 10s.
- A reclaimer eats an anchored enemy (Harvester, Bombarder, landed Pelter, an anchored Burrower) for 30 damage per second as armor-ignoring nanite damage.
- Wrecks give 25% more IC salvage and 1 alloy per heavy wreck.
- Nothing is aimed. Reclaimers choose the nearest anchored hull. It scales with the number of hangars.
- They ignore airborne and moving enemies, and are fragile at 40 HP.

**Enemy answer:** *Cleaner Screens*, a flak belt around anchored production. A Fear investment that fits the existing Flak Belt answer.

**Research gate and attachment:** Robotics + Nanotech (the existing salvage perk grows from this). Attached to `nanitefoundry`.

**Science:** Real. Robotic recycling and swarm disassembly is a live research area. Nanites are SCI-FI.

**Code hooks:** `nanotech` salvage effect (4139); the `smart` disassemble projectile (5529, 8508); `droneassembly` building.

**Size:** M, TM1.

**Why it's fun:** The Land Leviathan gets stuck, and the swarm slowly takes it apart.

## 5. Phantom Lattice

*Psionics meets shields: a field of decoys that makes missiles chase ghosts.*

**What the player sees and does:** Link Psionic Relays to a Shield Generator and a faint lattice of lights shows around them. Incoming homing missiles veer away, burst early or fly into empty sky.

**Mechanic and numbers:**
- Research costs 340 influence, 34s, danger sc 8.
- Lattice Node: 300 IC, 90 MP, 200 HP, radius 260, requires a Relay and a Shield Generator inside it.
- 70% of homing missiles and guided bombs fall for a decoy and lose lock. At 4 nodes in range, this rises to 90%.
- It does nothing to beams, plasma bolts, kinetic slugs, rods or Dome Breakers, and nothing to unguided bombardment.
- Volume scaling comes from node overlap.

**Enemy answer:** *Dumb-fire Carpet Pods*, plus a Fear investment in beam hulls (Orbital Annihilator). A direct counter that shifts the war to the shield and armor lines.

**Research gate and attachment:** Psistudies + Deflector Shields. It sits beside `minishield` as the psi route.

**Science:** Real-ish. Electronic decoys and chaff already defeat radar-homing missiles. The psychic part is SCI-FI.

**Code hooks:** `shieldgen` shieldR (4032); `psionicrelay` aura (4065); the explosive family handling in the Matrix (v4.15 changelog, line 482).

**Size:** S, TM1.

**Why it's fun:** You watch a missile salvo wheel around in the sky, confused.

## Hot take

The Exotic branches should stop being anti-everything and become *anti-one-thing*. Today bio, psi and antimatter each give you a generalist boost, so the enemy never has to change. If each late node is a hard counter to one enemy category (drones, ground columns, dense drops, anchored production, homing missiles), the fleet's Fear investments become a real conversation with the player.
