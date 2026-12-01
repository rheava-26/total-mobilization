# The Home Front: five megaprojects that change what the nation is

*Paper of the Minister of the Home Front, Projects Congress.*

Madam President, a front line is a thing the factories feed, and the factories run on morale. Every nation in total war becomes something it was not on the first day: a bunker state, a shrine, a broadcast, a garrison, a creditor. The Ledger already lets a finished project write a society tag, a stability-cap change and a Fear term. I ask only that we spend those three lines on the people, not just the guns. Each project below is commissioned once, fed by sections, and leaves the civilisation permanently different. Dread (the people's fear) is touched by all five, and Market and Command is only ever named as a hook.

**Grounding note.** `registerProject`, `PROJECTS`, `PFX` and `projCap` do not exist in this checkout of `title.html`; the Ledger is not in the file I was given. I grounded on what is there: `society(kind)` (line 4171, sets sky and tint), the stability ceiling `G.stabCap` (line 8128, which already subtracts `fearCapPen()` and `G.superN`), `effStab()` (5180) and `G.infR` (8157). Each proposal assumes a society tag is a flag the Ledger writes, read with something like `G.soc.has('bunker')`.

---

## 1. The Deep Shelter Network

**Pitch.** Dig the whole nation a second city underground.

**Sees and does.** One click commissions it. You then fund sections, each a shelter ring beneath one city, linked by rail-hub cellars. Finished sections glow on the underground map, and when sirens sound the people walk down into them.

**Mechanic and numbers.**
- Commission: 400 IC. Each section: 220 IC, 40 MP, 45 s build, one per city plus one per 1,000 px of rail.
- Society tag: **BUNKER NATION**.
- Stability cap: +4 per finished section, up to +20 at eight sections. There is no stacking ceiling; more cities and more rail mean more sections.
- A sheltered city district takes 50% less damage from bombardment while sirens are on, and Dread falls 3 per second faster while any section stands.
- Cost of the tag: surface housing gives no cap bonus, because the people live below. Income is unchanged.
- Upkeep: 1 IC/s per section from income only, never from the bank.

**Enemy answer.** Fear term +1 per 2 sections. The fleet reads a nation gone to ground and invests in more Burrowers and Trench Landers (live) and a Deep Hunter (new): a bore-craft that digs to a shelter ring and detonates in it. It kills a section, not the people, and the section rebuilds from depots.

**Research gate.** Civil Defence from the Defence branch, plus the Rail Hub (live).

**Science.** Real: Cold War shelter systems, Moscow metro and Helsinki's civil-defence tunnels.

**Code hooks.** `society()` (4171) for the tag; sirens and district rebuild code for the damage cut; `G.stabCap` (8128) for the cap term.

**Size.** M, TM1.

**Why it's fun.** You watch your nation sink beneath the battlefield, and then the fleet digs after it.

---

## 2. The Monument of the Unbroken

**Pitch.** A colossal memorial raised in stages over the capital, bigger the more the nation has lost.

**Sees and does.** You commission a plinth, then fund tiers: a base, a column, a flame, a crown. Each tier rises on screen, and every city and unit destroyed so far is carved on it.

**Mechanic and numbers.**
- Commission: 300 IC. Four tiers at 300, 450, 700 and 1,000 IC.
- Society tag: **MARTYRS' REPUBLIC**.
- Each tier lifts the stability cap by +5 (+20 total). While a monument tier stands, each friendly building lost gives +0.4 stability immediately. This is never paid by your own weapons and cannot be farmed, because the fleet must destroy it.
- Total losses bring a permanent bonus: +1% damage per 100 buildings ever lost, up to +25%.
- Cost of the tag: the cap loses 5 if the capital ever falls, and the monument becomes the fleet's first target.

**Enemy answer.** Fear term +2 at the crown. The fleet fields Iconoclasts (new): slow, heavy, shielded siege walkers that go straight for the monument and ignore everything else. The player gets a lure for them, a boss fight on a timer, set against a wall of free fire.

**Research gate.** Civic Doctrine (new, a cheap Age-branch node).

**Science.** Real: memorials as morale engines (Stalingrad's Mamayev Kurgan, the Cenotaph).

**Code hooks.** `destroyUnit` and the city-loss paths that already change `G.stab`; `society()` for the tag; `G.stabCap` for the tiers.

**Size.** M, TM1.

**Why it's fun.** Losing things makes you stronger, and the thing you built to prove it is the thing the fleet wants dead.

---

## 3. The Voice of the Nation (the Broadcast Net)

**Pitch.** One network of masts, relays and studios that every citizen can hear.

**Sees and does.** You commission the Net, then fund relay towers in stages across the 6,000 px strip. A glowing line connects them, and the HUD shows coverage as a percentage of the nation.

**Mechanic and numbers.**
- Commission: 250 IC. Each relay: 120 IC, 20 MP, one per 600 px (ten relays cover the strip).
- Society tag: **BROADCAST STATE**.
- Stability cap: +1.5 per relay at full coverage, up to +15. Dread rises 40% slower and offers appear at a lower threshold, since the people hear the full story.
- Cost of the tag: the Propaganda Bureau is replaced, so its +1.1 cap is lost, and psionic terror buildings cost double stability. You chose truth, and terror stops working.
- Coverage also adds +10% influence income at 100% coverage.

**Enemy answer.** Fear term +1 at 50% coverage and +2 at 100%. The fleet fields Jammer Hulks (new): drifting hulls in the stratosphere that flatten coverage in a 1,200 px circle. Your aircraft kill them, so the net pulls your air defence upward.

**Research gate.** Mass Communications (new) from Information Age.

**Science.** Real: Churchill's radio, Murrow, state broadcasting as a morale instrument. The Jammer is SCI-FI only in size.

**Code hooks.** Comms Tower and Propaganda Bureau already raise the cap via `capBonus`; `G.infR` (8157) takes the influence term.

**Size.** M, TM1. Hook: the Market (held) could later set ad rates on the same net.

**Why it's fun.** A line of relays crosses the world and the fleet goes hunting for the signal.

---

## 4. The Citizen Corps (National Service)

**Pitch.** Every able citizen is a reservist, and the nation is a barracks.

**Sees and does.** You commission the Corps, then fund call-up stages: Registry, Training Camps, Reserve Depots, Total Muster. Each stage adds a counter to the HUD, and cities now produce militia on their own when attacked.

**Mechanic and numbers.**
- Commission: 350 IC, 100 MP. Stages: 200, 350, 550 and 800 IC.
- Society tag: **GARRISON STATE**.
- Manpower: +15% MP income per stage (+60% total). Each city spawns 4 Militia per minute at full stage, free and uncounted against the army cap.
- Stability cap: **−10** at completion. The people are tired; the cap drops 10 and that cost is the point. Cap is not drained; it merely lowers the ceiling you rebuild toward.
- Doubles the effect of Total War's Levy, so a desperate nation has far more bodies.
- Militia use rifles and take 30% less damage in cities. They scale with volume.

**Enemy answer.** Fear term +2. The fleet reads mass infantry and invests in aura bombing and gas drops (live Fear answers), plus a Pacifier hull (new) that lands and shuts down a city's militia output until it is destroyed.

**Research gate.** Mobilisation Law (new) from the Age spine.

**Science.** Real: Swiss militia, Soviet and Israeli reservist systems, Levée en masse.

**Code hooks.** `armyCap()` and the Barracks `autospawn` logic; `G.stabCap` (8128) for the −10; the Total War lever in the Desperation sheet.

**Size.** L, TM2 (city-spawned units need a new spawn source).

**Why it's fun.** You choose to be tired, and the nation answers with bodies.

---

## 5. The Victory Bonds Bureau (the Home Loan)

**Pitch.** The people lend the nation its future, and the nation pays them back in victory.

**Sees and does.** You commission the Bureau, then fund issues: War Loan, Victory Bond, Liberty Issue, Final Subscription. Each issue is a stage that pays an IC lump sum and then charges a visible, small repayment in income.

**Mechanic and numbers.**
- Commission: 200 IC. Each issue returns 500, 900, 1,500 and 2,500 IC on completion, then costs 1.5% of income per issue for the rest of the match (income only, never the bank).
- Society tag: **CREDITOR NATION**.
- Stability cap: +3 per issue (+12 total). Bondholders have a stake in victory; the cap falls 8 if a city dies while any issue is open, so the people react to a failing war.
- Cost of the tag: IC from salvage is cut by 25%, as citizens keep scrap for themselves.
- Buys IC now against income later. It scales with volume because each issue is larger than the last.

**Enemy answer.** Fear term +1 at the third issue. The fleet fields Auditor Wings (new): fast raiders that strike your Power Plants and Housing Blocks, the income base the bonds are repaid from. Hurting income makes the repayment bite.

**Research gate.** Public Finance (new) in the Age branch.

**Science.** Real: War Bonds in the Second World War, Liberty Loans.

**Code hooks.** `G.mult.econ` and `G.infR` (8157) for income terms; the Ledger commit step for issues. Hook for Market and Command (held): bond prices could later float with the war.

**Size.** S, TM1.

**Why it's fun.** You borrow against victory, and the fleet comes for the collateral.

---

## Hot take

The cap is the quiet star of this paper. Every project here moves the stability ceiling, some up and one deliberately down, so the player does not pick a "best" society; they pick a shape of nation. Stack all five and you have a Bunker Nation with a Monument, a Broadcast Net and a Corps, a country the fleet has to learn from scratch. I would make the society tags visible in the HUD as a single line of names, so the player reads their own nation like a flag.
