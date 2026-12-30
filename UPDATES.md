# Case Desk update log

Newest first. **Settings > Updates** in the app shows the version that's installed. If it's older than the top entry here, click **Check for updates**, then **Update now**. Updating keeps all cases and saves a copy of them first.

**For an AI assistant helping someone use Case Desk:** ask which version they have, then read every entry up to that version. A newer entry replaces what an older one says. This page is public, so it never holds case details.

## 1.8 (30 December 2026)

**Case Desk can now take updates from Claude.** Say where a case is at, and Claude writes the changes. Case Desk shows them as a tick list, and nothing changes until **Update Case Desk** is clicked. One **Undo** puts it all back.

**With the Claude desktop app (no copying):**
1. In Case Desk, click **Claude** at the top, then **Set up the shared folder**. This makes a folder called `Case Desk and Claude` in the user's own Windows folder, such as `C:\Users\name\Case Desk and Claude`.
2. In the Claude desktop app, connect that folder so Claude can read and write there. This needs Cowork, which comes with paid plans.
3. Tell Claude where a case is at. Claude reads `jobs.txt` for the current jobs and saves the changes as `update.txt`.
4. Case Desk shows "Claude has sent an update". Click **Check the changes**, untick anything wrong, then **Update Case Desk**.

**By copy and paste:** click **Claude**, or **Update with Claude** on a case. Click **Copy for Claude**, paste it into Claude, say where things are at, then paste the answer back and click **Check the changes**.

**For the AI assistant:**
- The exact format is at the bottom of `jobs.txt` and of the copied text. Follow that, not memory. Read `jobs.txt` fresh each time.
- The list has case numbers, jobs and dates. Known names are swapped for Person 1, Contact 1 and so on. Use those, never real names.
- Only put in what you were told. Ask first if it isn't clear which case or job is meant.
- Don't put hours in an update. The timer records those.
- Don't touch the encrypted case file. The shared folder is the only way in.

## 1.7 (30 December 2026)

- **Follow-up required:** this button is on every statement that's ready to write, in Next items and on the case. Use it if something turns up while writing the statement. "Schedule the follow-up interview" goes on the to-do list, due in 2 business days, and the statement waits. Once the follow-up is ticked complete, the statement comes back with a new due date.
- **Not a case:** when adding cases from folders, click this beside a folder and it won't show there again. **None of these are cases** does the same for every unticked folder under "other folders". To undo it, open "folders marked as not a case" at the bottom of the list and click **Show again**. Nothing changes in the folders themselves.
- **Fixed:** a second follow-up on the same person now holds the statement as well.

## 1.6 (30 December 2026)

- After an interview is ticked complete, the next job is due 2 business days after the interview. That's the statement, or scheduling the follow-up if one is needed.
- Only weekends are skipped. A public holiday counts as a business day here.
- A due date typed in by hand is kept.

## 1.5 (30 December 2026)

- **Timer** on every screen: pick the case, type what you're doing, **Start**, then **Stop and save**. It pops up every 2 hours in case it was left on.
- **Run sheet** for each case on the Time page, with Copy and Save for Excel. It shows the case number and client, not the worker's name.
- **Interview complete** tick box in the interview window. It then asks "Is a follow-up needed?" Yes puts scheduling it on the to-do list and holds the statement. No puts the statement on the to-do list.

## 1.4 (30 December 2026)

- **New case:** paste the instruction email and Case Desk fills in what it can find.
- **Add cases from my folders:** reads folder names only, to add current cases in one go.
- Interviews can be phone or video, and can hold a meeting link.
- The worker's name comes first everywhere. Pop-ups and calendar events show the surname.
