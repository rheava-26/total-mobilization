# Research Congress: register

The Research Congress filed four papers with 20 proposals. The Inspector cut six, merged two into other entries and fixed most of the rest, so this register holds 12 entries. The Congress proposes three things: lies told to the Autofleet's sensors, armour rot and shredding for enemy ground hulls, and a research board that commits the nation to a doctrine in one click. The three strongest ideas are Spoofed Scans, Rust Culture and Penning Minefield. Two duplicate charges rest on Desperation offers (Smog Veil, The Drowning, Grey Goo, Scorched Earth, Reactor Overload) that the Inspector could not find in the file, so the President should confirm those charges before they are final.

## The register

- [ ] **Spoofed Scans**: You build cheap Spoof Beacons and set one standing false picture of your army, so the fleet's 45-second scan reads that picture instead of your real forces.
  - Beacon 40 IC, 0.2 IC/s upkeep. Each beacon adds 3 phantom units to the scan and 1.5 phantom points to one axis. Phantoms cost 6 IC each. Gate: about 170 influence, needs SIGINT Net. Size M, TM1.
  - Enemy answer: after three wrong reads the fleet builds Ground-Truth Probes (60 HP). Each probe breaks the lie within 600 px until it is shot down. Fear 4 adds a Probe Escort Screen.
  - Inspector: FIX, rank 1. The HEAVY axis does not exist. The face choice now uses the real axes: AA, Lasers, Infantry, Robotic, Navy and Space. Phantoms add counts to the scan total. A wrong investment is wasted, not refunded. The hijacker is not extended.

- [ ] **Rust Culture**: You build Culture Vats beside a Gene Facility. Enemy ground hulls that march over the seeded ground lose their armour and flake, and the rot spreads to the hulls beside them.
  - Research 330 influence, 32 s, dangerous (unrest 8). Vat 260 IC, 90 MP, 200 HP, seeds a 400 px patch. Armour falls 2% per second to -60%, and spreads to neighbours at 1% per second. Ground hulls only. Gate: Biotech and Nanotech, with Cloning Vats as a side gate. Size M, TM1.
  - Enemy answer: Autoclave Landers with heat hulls, and Scorch Drops. That is a heat Fear investment, so lasers and plasma counter it.
  - Inspector: KEEP, rank 2. A clean ground-only armour shred. The hooks (genefac and the damage path) check out. Keep it strictly ground armour so it stays apart from Grey Goo.

- [ ] **Penning Minefield**: You build Trap Satellites in orbit. When a dense skyfall clump passes through, the trapped antimatter detonates on it in a white flash.
  - Research 420 influence, 40 s, dangerous (unrest 10). Needs Rare Earth, Antimatter and Orbital Command. Satellite 300 IC, 80 MP, 90 HP, one lift, stores 20 antimatter. Fires when 8 or more hulls sit within 140 px. Burst is 260 damage in a 220 px radius, rising with clump size to x2.5 at 20 hulls. Size M, TM1.
  - Enemy answer: Dispersal Drops, where the fleet spreads its descent. That is a Fear investment. Lure Hulks already exist as bait.
  - Inspector: FIX, rank 3. The flat 260 damage is a one-shot early and does nothing at Fear 4, because hull HP scales with time. Scale the burst with time and clump size, and state the formula in the entry (the formula is still to be written). The clump trigger stays. Antimatter is shared with the strike, so the cost is real. Keep it strictly a clump trigger so it does not overlap Reactor Overload.

- [ ] **Anti-Guidance**: Jammer Masts blind enemy homing weapons inside their dome, and enemy bunker-busters land off target. The psi route adds Lattice Nodes that draw homing missiles onto decoys.
  - Defense route: Jammer Mast 150 IC, 2 IC/s upkeep, 420 px dome. Bunker-busters inside land 250 px off target. Gate: SIGINT Net and Point Defense. Psi route: Lattice Node 300 IC, 90 MP, 200 HP, 260 px radius. Needs a Psionic Relay and a Shield Generator in range. 70% of homing missiles take the decoy, 90% at four nodes. Gate: Psionic Studies and Deflector Shields. Size M, TM1.
  - Enemy answer: home-on-jam hulls, a Fear investment that dives at the strongest mast. They need their own kind name, not Whistler. The psi route meets Dumb-fire Carpet Pods and a Fear investment in beam hulls.
  - Inspector: FIX, merged from Cold Iron (E3) and Phantom Lattice (X5), rank 4. The paper had the direction backwards. `jammed()` (5623) blinds your missiles, so mirror it from enemy to player. Interception is already universal (v3.71, v3.88), so the new part is the bunker-buster scatter. The build brief must cite the bunker-buster spawn path, which the paper did not give.

- [ ] **SIGINT Net with Counter-Battery**: Every Radar feeds one signals picture of the fleet's plan. With enough Radars, each enemy artillery shot is traced to its firing hull, and your long guns turn to it.
  - SIGINT Net about 120 influence, needs the root era. Four Radars name the next Fear investment 30 s ahead. Twelve paint the next skyfall zone. Thirty-three show the 45-second scan live. That stacking is intended, so there is no cap. Counter-Battery top tier about 260 influence, needs Directed Energy. Each Radar within 800 px cuts 8% off the 1.2 s trace time, to a 0.3 s floor. Tagged targets take +60% artillery damage for 8 s. Size M, TM1 for the net. The trace tier is L, because it needs a source tag on each projectile.
  - Enemy answer: Radar-Hunters home on emitting Radars and count as `norm.sigint = radars / 20`. A buried Radar is immune but sees at half range. Shoot-and-Scoot hulls and Smoke-and-Decoy launchers answer Counter-Battery.
  - Inspector: KEEP, rank 5, merged with Counter-Battery (E4). Use Radar only, because Antenna Array has no hits in this file. Rename the hunters so they do not share a kind with the whistler (the name is still to be set). The Long Gun bonus and the interception bullet are dropped. Shells are tagged by their firing hull through a source field on the projectile.

- [ ] **The Docket: Queue Branch and Junctions**: One click queues every node of a research branch in order. A few junctions between branches change the sky once both sides reach tier 2.
  - Uses the existing research queue and the `pre` links. Two or three junctions. A junction opens when both parent branches reach tier 2, and each one names the Fear term it adds. Size M, TM1.
  - Enemy answer: each junction's named Fear term.
  - Inspector: FIX, honourable mention. A queue alone is a duplicate, because `startResearch` and `tryStartQueue` (5299, 5318) already run a queue. Do not rebuild the 28-node board. The junction is the part worth building, and it writes a society tag through `society()` (4171).

- [ ] **Cloud Seeding**: Seeding Arrays raise a storm over your cities. Lightning from it strikes enemy flyers and high hulls in the upper air, and rain slows enemy ground units in the zone.
  - Array 90 IC, 600 HP, 4 IC/s upkeep. Each array makes a 500 px storm cell. Each cell strikes every 2.5 s for 60 electric damage, with a 120 px chain. Gate: Directed Energy and Point Defense. Rain slows enemy ground units to 80%. Size M, TM1.
  - Enemy answer: Earthed Hulls at Fear 1 take 0.4 times lightning damage. At Fear 3 a Storm Eater absorbs strikes in a 400 px radius.
  - Inspector: FIX. Strike rate is linear in arrays, so the 0.4 times arrays^0.8 cap is gone. Damage scales with time. The garbled manpower line is removed, so the entry keeps one upkeep line. Open: rain puts out every fire in the zone, which also puts out the player's own firestorms. The Inspector gave no fix, so the President decides. The Planet Scar cost waits for the Scar decision.

- [ ] **Swarm Dominion** (touches held: drone pilots): Dominion Pylons beside Psionic Relays turn nearby enemy drones, bombpods and kamikaze hulls to your side for a set time.
  - Research 400 influence, 38 s, dangerous (unrest 10). Pylon 340 IC, 100 MP, 220 HP, 300 px field. Claims one hull every 2.5 s per pylon, up to six at a time, each for 40 s. 8 IC salvage per claim. Upkeep 1.5 influence/s per pylon. Gate: Applied Psionics and Automation. Size M, TM2 as written (the paper said TM1, but no team-flip model exists).
  - Enemy answer: Mute Hulks, a Fear investment that release drones only outside your field. A homing counter-hull (name still to be set) deals double damage to pylons.
  - Inspector: FIX. Select by kind (drone, bombpod, kamikaze), not by HP. Drone HP is 16 times time, so a 120 HP cut-off fails at about time 7.5. Drop the army-cap exemption. Claimed hulls are timed and mechanical instead. Heavy, boss and shielded hulls stay immune. This is the mirror of the enemy hijacker and adds no player drone hacking.

- [ ] **Datalink Exploit**: A Datalink Cutter in the sky shifts where enemy drops land inside its dome, by a fixed amount you can see on the map.
  - Cutter 520 IC, 6 IC/s upkeep. A pulse every 25 s, automatic. The landing shift is a set bias, not random. Gate: Spoofed Scans and Anti-Guidance, plus Space Age. Size S, TM1 for the cut-down version (my estimate).
  - Enemy answer: after two cut-ups the fleet drops a Datalink Relay Hull early in each wave. It negates the cut within 700 px. Fear tracks cutters as `norm.cut = cutters / 6`.
  - Inspector: FIX. The pitch says "choosing where it falls", but the paper used a random plus or minus 500 px. Use a set bias. Ship only the landing shift in `doSkyfall` (6670) and `phase3Skyfall` (7439). Drop the hijacker stall and the formation model. The formation model is TM2 and is not in this register.

- [ ] **Ridgeworks**: Ridge Engines dig a moat or flatten a plateau along a line you set, one step at a time, with no clicking.
  - Engine 220 IC, 450 HP, buried, 6 IC/s upkeep. Works a 700 px span, with one step every 8 s. Moats sink to -0.55. Gate: Robotics and Mantle Forge. Size L, TM1, with the level cap raised to match the engine count.
  - Enemy answer: not yet named. The paper's Earthbreaker and Grader answers were built for ramparts. The moat and plateau answer must be written before this ships.
  - Inspector: FIX. The rampart claim is FALSE. `passable` (1718) tests water only, and no code stops ground units at a high ridge. Engines work only Moat and Plateau, which `passable` and `isWater` already honour. Raise the level cap with the engine count, because `capLevels` (1686) evicts past 220 and rebuilds terrain on every push. The moat duplicates The Drowning, a Desperation offer not in this file. The rampart is dropped here. The President may bring it back as a real elevation block (L, TM2).

- [ ] **The Reveal**: The research board shows only nodes within reach. The rest appear as dark outlines until a lab or resource unlocks them.
  - Three states: hidden, outline and open. Unlocking one shows the first-sight toast and gives +2 influence momentum. Built on `resLocked` (5284) and its reason strings. Gate: `srReq`, `bReq` and `pre`. Size S, TM1.
  - Enemy answer: none on visibility. Fear fires only when a node completes, never when it is seen.
  - Inspector: FIX. Fear on visibility punishes looking, and the paper gave no buff for it to answer. Silhouettes are cosmetic only, with no hidden state. Keep the free first-sight toast.

- [ ] **Verdicts**: A dangerous research node ends in one card that asks how the nation will use it. The player picks one of two outcomes.
  - Only nodes with `dang` set. Each outcome writes one society tag. Size M, TM1 once the Desperation verdict card exists. That card is not in this file yet.
  - Enemy answer: the fleet answers the outcome chosen, not the node. Both outcomes are valid.
  - Inspector: FIX, folded into the Desperation verdict card (A5). Do not build a second system. The paper's NO refund and `dangCap` removal make a loop: research, refuse for a refund, reopen at the remaining cost and retake the hit. Fix: no refund and no `dangCap` removal after completion. Offer the choice on `dang` nodes only.

## Cut

- **Lead Time** (A3): CUT. It slows the player's own research with no overpowered node behind it.
- **Refit Convoys** (A4): CUT. It denies the army an instant upgrade, breaks the per-base unit cache in `effDef` (3971), and its gap claim is false.
- **Reclamation Swarm** (X4): CUT. It duplicates the Nanite Foundry, `salvageRefund` and Grey Goo, and 30 damage per second cannot touch a Leviathan. Its one fresh part, 1 alloy per heavy wreck, folds into `salvageRefund`.
- **Fog Banks** (G3): CUT. It duplicates Smog Veil, and its six-ship limit is a stacking cap.
- **Burn Belts** (G4): CUT. It duplicates Scorched Earth and the Firestorm strike, and carries a hidden stability tax and friendly fire.
- **Quagmire** (G5): CUT. It duplicates The Drowning, its `isWater` sinking hook does not exist, and 15 HP/s does nothing to Leviathan-class hulls. Its x0.4 slow may fold into Ridgeworks as a shallows band if wanted.

Merged into other entries, not cut: Counter-Battery (E4) into SIGINT Net, and Phantom Lattice (X5) into Anti-Guidance.

## Notes

- **Not in the register: Planet Scar.** It is a new global stat with few triggers left. Cloud Seeding and Ridgeworks both survive, so the President must decide whether to build it. If it is built, it should reuse the society tag instead of a new number.
- **Held check.** Only Swarm Dominion is tagged. Spoofed Scans, Datalink Exploit and Anti-Guidance leave the enemy hijacker alone and add no player drone hacking. No entry touches the other held items the brief names.
