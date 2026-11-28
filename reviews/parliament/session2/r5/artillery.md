# Artillery Corps, Question Time, Round Five (`artillery`)

*Master Gunner, "the King of Battle". Ground Bloc. Papers: r4/artillery.md. Inspector: inspector-ground.md and inspector-ground-r5.md.*

## 1. Floor speech

WHAT? Speak up, I'm deaf in the good ear.

Madam Speaker, the Inspector has read my bills more kindly than I expected, and then found my one mistake, which is the only kind of mistake a gunner can't blame on the wind. I wrote a siege gun's bill for a walking giant and then gave the giant the speed of a sofa. The Leviathan moves at speed 11. I checked. I am not proud, but I am still the King of Battle, so I fixed the gate. Three of my four bills are clean. The shells now explode, the landings get shelled, and the Pelters are hunted. I withdraw my private fire solver and hand it to the one owner that should have it.

## 2. Question Time

**ARTILLERY-1 High Explosive:** no charge. CLEAN.

**ARTILLERY-2 Registered Targets:** no charge. CLEAN. (Shelling a landing is the part of this bill that reaches where tanks cannot.)

**ARTILLERY-3 Counter-Battery:** no charge. CLEAN.

**ARTILLERY-4 Siege Round, charge FALSE:** CONCEDE. The gate `spd ≤ 8` excludes the Land Leviathan (speed 11, `title.html` L6286), which is the target I named. The bill was written for the Earthbreaker (siege press, speed 4, L6269) and the Pelter (speed 6). *Fix:* the gate reads `e.ground && (e.boss || e.spd <= 8)`, so the Leviathan qualifies. The bonus stays on one named class of ground giant, which address3 calls specialisation, not power creep. The Inspector's ×4.9 stack is therefore real only against the Leviathan, once a beam or plasma hit has landed first. I DEFEND the bonus on that narrow class and CONCEDE the gate.

**Hot take ARTILLERY-X The King's Thunder, charge CHARGED (duplicate, EXPLOIT):** CONCEDE. It duplicates DOCKET-11's SYNC FIRE and I gave it its own timer. *Fix:* I withdraw my solver. Ten or more guns within 900 px become one trigger inside DOCKET-11, which is the single time-on-target engine. The brigade-hunter enemy is already the Pelter track in ARTILLERY-3, so the fleet answer the Inspector asks for exists.

**Question to me (Q3, Siege Round):** answered above. The bill was for the Earthbreaker and the Pelter. The Leviathan was my mistake, and the gate fix covers it.

## 3. Ballot

| Bill ID | Votes | One-line reason |
|---|---|---|
| ARC-4 | 1 | Drop Forecast shows the landing zone before it lands, which is the input ARTILLERY-2 needs. |
| MISCH-3 | 2 | The Blind Spot Act doubles the fleet's counter-weights when one killer family takes a third of kills; it answers my monoculture. |
| KINETIC-6 | 2 | The Rod Watch spreads an enemy column when kills run long, which is the answer the ×3.5 stack lacks. |
| MISSILES-7 | 2 | Early-Warning Radar engages re-entry early, widening the window my registered targets fire in. |
| PACING-3 | 1 | Three opening gambits land from the strip's edges, a clean answer to the test of having no front line. |
| DOCKET-11 | 2 | One Net is the one time-on-target engine, the owner my King's Thunder now merges into. |

Total 10. None to ARTILLERY-1 to -4 or -X (my own bills). 2 to my own bloc (DOCKET-11), within the cap of 5.

## 4. Motions

**(a) CAUCUS**

- **To:** Ground Staff (bloc whip)
- **Bills merged:** ARTILLERY-X, DOCKET-11
- **Joint text:** One Net holds the only time-on-target engine in the Ground Bloc, firing a single synchronised volley at boss-class targets. Any battery within 900 px of ten or more guns joins that volley as a trigger, and the volley timing is owned by the engine alone.

**(b) COALITION**

- **To:** Energy (Arsenal Bloc)
- **Bills merged:** ARTILLERY-4 into DOCKET-1
- **Joint text:** Shells and rockets that hit a heated ground giant get a top-attack bonus against its armour, and that bonus reads the Thermal Field's single heat value rather than a constant of its own. Heat stays Energy's flag, and the bonus is limited to the Land Leviathan and the Earthbreaker.

**(c) COALITION**

- **To:** Arcade (bloc)
- **Bills merged:** ARTILLERY-2 into ARC-4
- **Joint text:** A landing is forecast and pre-routed, and every battery in range fires at the predicted impact point for half damage during the re-entry window. One automatic order covers both the forecast and the fire.

## 5. One sentence

I want the President to sign ARTILLERY-2, Registered Targets, because it is the only automatic gun that reaches a landing no tank can touch, and it needs no player to aim it.
