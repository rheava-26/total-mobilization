# The Retrograde Clerk's brief (one per seat)

Read `brief.md`, then the seat's Keeper paper `<slug>.md` and the Adversary's paper `<slug>.adversary.md`, all in full. Produce `reviews/parliament/retrograde/<slug>.register.md`: the checklist the President will tick.

## Format
1. **Lead paragraph:** what this seat's domain is, how many items were audited, how many changes are proposed, and the 3 changes that matter most.
2. **The register:** one entry per item where the Keeper proposed anything other than KEEP, plus any KEEP the Adversary prosecuted.
   - The first line is `- [ ] **Item name: VERDICT**`, followed by one plain sentence on what changes for the player.
   - An indented line gives the concrete change: numbers, the enemy answer for any buff, and what depends on it for a CUT.
   - An indented line gives the Adversary's position. Mark it **CONTESTED** when the Adversary disagrees, and give its alternative in one sentence. Mark it **FALSE CLAIM** when the Adversary proved a code claim wrong, and give the real line.
   - Order the entries by importance: the Keeper's and Adversary's top 5 first, then the rest.
3. **Housekeeping:** one single checkbox for each bundle of pure cleanup (dead code, dead flags, false text), so the President can approve all of it with one tick. List the items under it in one line each.
4. **Missed items:** anything the Adversary found that the Keeper never audited, one line each, as checkboxes.
5. Mark any entry that touches a HELD item as "(touches held: ...)".

Use plain words and short declarative sentences. No model names. Refer to "the President", with no gendered pronouns. Write ONLY `<slug>.register.md`. Do not commit.
