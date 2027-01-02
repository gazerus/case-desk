# Case Desk update log

Newest first. **Settings > Updates** in the app shows the version that's installed. If it's older than the top entry here, click **Check for updates**, then **Update now**. Updating keeps all cases and saves a copy of them first.

**For an AI assistant helping someone use Case Desk:** ask which version they have, then read every entry up to that version. A newer entry replaces what an older one says. This page is public, so it never holds case details.

**Start with the [guide](GUIDE.md).** It covers what the person can ask you for, how to send it to Case Desk, and what to keep out of the chat.

## 3.34 (2 January 2027)

**Fewer jobs on show.** Jobs that belong together are now one line, such as **Contact the employer** (the call, then the email if there's no answer) or **Statement** (from the transcript to the signed copy). Click the line to see each part. Every part keeps its own tick, date and history, so nothing in an open case is lost.

- A case now has eleven steps, with plainer names. **Redact the files** is step 2.
- Setting up the run sheet, the upload list, and checking the templates (when Case Desk can already find them) no longer show as things to do, and nothing waits for them. They're at the bottom of **All the steps**, under **kept in the background**.

**Still missing.** The Documents, allegations and conflicts section is gone from cases that use the eleven steps. In its place is one line, such as "2 documents to come, 1 allegation still to put to someone". It only shows when something is on the list, and opens to the details. Employer documents you're waiting on are there too. If Claude hasn't sent its list for a case yet, the case says so.

- When a document you asked for turns up in the case folder, Case Desk marks it received. If it isn't sure, **Needs you** asks.
- The list comes from Claude. You can still add to it yourself, under **More for this case**.

**Redact one after another.** Needs you and step 2 show how many are done, such as "Redact the files: 3 of 8". After each save, **Next file** opens the next one. What you decided on earlier files in that case is remembered.

**Run sheet kept outside Case Desk.** Tick this in **Edit case details** and the timer buttons and run sheet jobs go away for that case.

**Someone new at the employer.** Tell Claude, and Case Desk asks you for the name. Open jobs move to the new person. Finished jobs and interviews stay as they were. You choose if the old contact still gets the emails.

**A witness who comes up late** shows "Waiting for the OK to contact" until you say the client is happy with it.

**Check for a conflict** now has both answers: **No conflict**, and **There is a conflict** under More.

**For an assistant:** `jobs.txt` now starts with two lists that cover every case. READY NOW is in order of the client's deadline and says which jobs need the person. WAITING says when each one comes back. Use them to give one next job at a time. All the old lines and codes still work, including codes for jobs in the background.

- `write: TEMPLATE | add: We still need the roster.` puts extra words in a template email, just before the sign-off. The template's own wording doesn't change, and the person sees it first and can take it out.
- `new contact: employer rep | from 15/01/2027` asks the person to type in the new name. Never send the name yourself.
- Once you've read a case's redacted files, send the allegations, conflicts and missing documents without being asked. `jobs.txt` says which cases still need this. If there are none, send `document: none`.
- `interview: the supervisor | witness`, sent after the client has been told about the witnesses, waits for the client's OK.

## 3.33 (2 January 2027)

**A case opens in a simpler order.** From the top: how to reach the worker, the due date, **Needs you**, where everyone is up to, and the case files. Everything else is still there, folded underneath.

- **Worker's phone and email at the top,** each with **Copy**, and whether it's physical or mental health. **Change** edits them. If there's a solicitor, it shows the solicitor's details and "Contact only the solicitor" instead. These details stay on your computer.
- **Needs you** lists only what you can do now, with one button for each. **More** has the rest, such as **Start timer**, **Log contact** and **Not now**. Jobs Claude can do the bulk of are in their own folded list, **Claude can do next**. When there's nothing, it says so.
- **One line for each person,** with where they're up to and what's next. Ready is at the top, then Waiting, then Done. Click a line to open that person. It also counts how many witnesses you've heard from.
- **Case files** shows how many files have been redacted, such as "3 of 8 redacted".
- **All the steps**, notes, documents, allegations, conflicts and the less-used buttons are folded. They stay open if you open them.

**The redacted copy and the original together.** In Case files, each redacted file has **See redacted**, **See original** and **See both**. See both puts them side by side at the same page, with what was hidden marked. If Case Desk can't tell exactly where a hidden word is on a page, it says so. The original stays on your computer.

**Scripts and templates, on every page.** The button is at the top of the page and in each case. It shows the call scripts, then the emails and forms, for that case's client and state, with a search box.

- Call jobs have **Open the script**. It opens on screen with the phone number, **Log contact** and the names filled in. Your script file isn't changed.
- Case Desk finds scripts in the client's templates folder, or a Scripts folder beside it. You can also choose the folder once for each client.

Cases still in the old job order keep their old layout, with the new details and button at the top.

**For an assistant:** nothing you send has changed. The person's screen has. When you tell them where something is, use the names above: **Needs you**, **Where everyone is up to**, **Case files**, **All the steps** and **More for this case**. Don't send a worker's phone or email. They type it into Case Desk.

## 3.32 (2 January 2027)

**Claude's updates go in by themselves.** While Case Desk is open it looks in the shared folder when it starts and every 15 minutes. Changes to jobs, dates, interviews, waiting records, time and notes go straight in. **Check for Claude tasks** still does it straight away.

- A green bar says what changed. **Undo** takes back that whole update, but leaves anything you've changed since and tells you what it left.
- **See what changed** lists recent updates. It's also under **Claude** > **Recent updates**.
- Some things still wait for you: hiding details, filing, emails and documents, recordings, client settings, case folders, and anything that isn't clear or doesn't match a case.
- Nothing goes in while you're part-way through a form or a document you're redacting.
- To go back to checking everything first: **Claude** > **Ask me before updates go in**.

**What came from Claude, beside the run sheet.** Open a case's run sheet to see each thing Claude sent, when it came in, and when it was done if you told Claude. **Add time** fills in a time entry for you to check and save. It never adds time or guesses minutes, and it shows what's already on the run sheet.

**Every open case can move to the new job order.** Some were refused, with "Case Desk can't move this case without changing something that's already done". It happened when a job was marked as waiting with **Not now**, such as the first email to an employer. Now only what's still to do is rearranged. Finished jobs, times, bookings, tries, chase dates and postponed jobs stay exactly as they are, and the screen names any job left alone because you're waiting on a reply. Go to **Cases** > **Check it**. Nothing changes until you choose.

**Key dates from Claude's timeline.** When you ask Claude for a timeline, plan or schedule for a case, it also sends the dates still to come. They show in **Meetings & Deadlines** with the case.

- **Done** ticks one off. **Change** lets you edit or remove it.
- If the timeline changes, Claude's new list takes the place of its last one. A date you changed yourself stays.
- They never change the case deadline or a booked interview.

**Two jobs can't end up waiting for each other.** **Not now** no longer offers a job that can't be done until this one is finished.

**For an assistant:** updates now go in by themselves, so send only what the person told you or what you did together, and send it as it happens. Say what you sent in a line or two, and don't say it's in until `jobs.txt` shows it.

- Any line except `write` can end with `when:`, `with:`, `how:` and `outcome:`, such as `done: CODE | when: 15/01/2027 10:05 am to 10:20 am | with: Contact 1 | how: phone | outcome: agreed to Tuesday`. Use the real times you were given. If something's missing, ask one short question that covers all the gaps, and never make up a date, time or outcome.
- `work: Drafted the interview questions | when: 15/01/2027 1:00 pm to 1:40 pm` is for work that fits no job, including work you did together. It only goes in the log.
- Only a `time:` line puts time on the run sheet.
- `jobs.txt` lists any lines that are waiting for the person to look at.

There is also a new line for dates, `key date: Statements signed | 12/01/2027`. Send it without being asked whenever you give a timeline. Send the whole list for the case each time, with the same words for a date that has only moved. `key date: none` clears it. Only send dates still to come, never the history of the claim, and leave out the client's deadline and booked interviews. `jobs.txt` lists the key dates already in Case Desk.

## 3.31 (2 January 2027)

A quick fix for two faults.

**Job names squashed to one letter per line.** A job with a lot of buttons, such as "Request witness details", left no room for its name. The name now always gets its space, and the buttons go underneath when they don't fit beside it. This covers the case window, **Next items** and every other list, in small windows and with larger text.

**"Contact only the solicitor" when there isn't one yet.** If the solicitor box says something like "will be getting one", Case Desk now says the worker *may be getting a solicitor*, and to check before contacting them. The jobs to call and email the worker come back, with **Check if they have a solicitor** first. Cases already like this fix themselves when Case Desk opens. On the case, click **They have one now** or **They don't** once it's known.

**For an assistant:** `case details: may be getting a solicitor` sets this. Ask the person before drafting anything to that worker.

## 3.30 (2 January 2027)

**Not now: for a job that can't be done yet.** Every job has a **Not now** button, with three choices:

- **I've contacted someone and I'm waiting to hear back.** Put in who, how and when. The job stops showing as overdue and comes back for another try 2 days later, or the next working day after that. You can change the date.
- **Another job has to be done first.** It comes back when that job is ticked.
- **Put it off until a date.** It comes back on that date.

Until then it sits under **Waiting or postponed**, folded up at the bottom of Next items. **Bring it back** undoes it. The case deadline stays in Meetings & Deadlines.

**Every try is kept.** When the chase date comes, click **Tried again**. If you were told to contact someone else this time, change the name and email. The job keeps the whole list: who, how, when, and that there was no reply. If one email covered two jobs for the same people, tick the other one too. The two also sit together in Next items.

**Case Desk watches for the reply.** An email from anyone you've tried for that job, or from someone else at the same business, pops up a message and puts the job at the top of Next items with the email ready to open. Then choose **Job done**, **More to do**, or **Not an answer** for something like an out-of-office. If those people are on more than one case and the email doesn't say which, Case Desk asks and doesn't guess. Gmail, Outlook and Bigpond style addresses only match the exact person.

**All of it works from the Cases page too.** Meetings & Deadlines is now there as well. Each case's box says when a reply is in, how many jobs are overdue and how many are postponed. Open the case to see the reply at the top, and every job there has the same buttons.

**Files open in front.** Documents, PDFs, folders and emails you open from Case Desk now come to the front instead of opening behind it.

**Case files folds up.** Click its heading to open or fold it. It now has an arrow, and each case stays how you left it, even after closing Case Desk. Folded, the heading still shows how many files are left to redact.

**Check for Claude tasks is smaller** until there is something from Claude to check.

**Updates are easier to see.** When a new version is ready, a yellow bar stays at the top of every page, and of an open case, with **Update now** and **Later**. Later hides it until tomorrow. Case Desk now looks every hour, and never updates over something half typed.

**Who's who.** Open a case and click **Who's who** to see what Claude's codes stand for: the real name, their role, which files and pages they are in, and their number in Claude's job list.

- Search by code, name or role. "person 8" or just "8" will do.
- A role comes from the case or from the files. Click **Add role** to put in one that is missing.
- It says when two codes could be the same person, such as where a name was written two ways.
- **Copy code** is for when you answer Claude, so the real name never has to be typed.
- It stays on this computer. Nothing in it goes in the shared folder.

**The redactor catches more by itself.** These could slip through before, mostly where a name was made of ordinary words:

- Parts of a date of birth, such as a day, month or year in its own box on a form.
- Shorter ways of writing the employer's name, including initials, run together, split over two lines, or with a letter read wrong off a scan. This needs the employer's name on the case.
- The names that follow labels such as "Treater details:", "Hospital:" or "Social media:".
- Business names where only half was hidden.
- ABNs, licence numbers and web addresses with odd spaces in them.

**A last check before Save for Claude.** Case Desk looks over the finished words again for those same things, and for an employer's name or web address someone chose to show. Anything it finds goes under **Still showing**, and has to be hidden or marked as fine before saving.

**Claude can point to a spot, and Case Desk opens it.** If Claude sees a private detail in a redacted copy, it sends the file, the page and a few words beside it. After **Check for Claude tasks**, open it from **Ready for you to check**. Click **Redact**, then **Show me** goes to each spot. Nothing is changed until you hide it and save.

**A copy keeps its name.** Redacting the same file again replaces "claim file 4" with a new "claim file 4", instead of giving it a new number.

**No more mystery files.** In **Case files**, under **For Claude**:

- Each copy says which file it came from, and which pages couldn't be read, for files redacted from now on.
- **Numbers that aren't there** says what happened to each one: replaced, taken back, or missing for some other reason.
- **Redact again** opens the original, so there's no need to work out which file it was.

Copies Claude already has aren't checked again by themselves. Use **Redact again** on any that matter.

**For an assistant:** there is a new line for `update.txt`, one for each spot: `check: 40112 claim file 1.docx | page: 10 | near: [PERSON-3], we're | the employer's name`. Put a few words from just before or after the detail, never the detail itself. `jobs.txt` now says which claim files are ready, which have been redacted again, which pages couldn't be read, and what happened to any missing number.

There are new lines for jobs that are waiting: `tried:`, `replied:`, `postpone:`, `waits for:` and `bring back:`. `jobs.txt` shows postponed jobs and every try, with Contact numbers in place of names. It now starts with the Case Desk version, and ends with how to ask for an improvement to Case Desk. The address that goes to is typed in once, in **Settings**, and isn't in this guide.

## 3.29 (2 January 2027)

**A short note on what each file is.** Open a case > **Case files**. Each file now has a note under its name, such as "Questions the insurer wants answered". The file itself is never renamed.

- Case Desk has the first go, from the headings and opening words in the file, and then from its name. It reads the file on this computer, and only while Case files is open on the screen.
- Its own notes say "(a guess)". **Keep** accepts one and **Edit** changes it. Once a note has been kept or edited, Case Desk never changes it.
- If it can't tell, it gives the file's own heading in quotes, or leaves the note blank. **Add a note** fills it in.
- PDFs, scans and photos need the page reader. Until that has been downloaded, Case Desk goes by their names.

**See what Claude has.** At the bottom of the case's folders, **For Claude** shows what is in the shared folder for this case right now, and which file each copy came from. **Open** shows the copy and **Take it back** removes it. The original says "Original. Redacted copy is in For Claude". No folders have moved.

**Ignored files stay in their own folder.** Each folder has its own folded line, such as "15 ignored files", with **Bring back** on each one. It replaces the single line at the bottom.

**Save for Claude says what it's waiting for.** While the button is greyed out, a yellow box beside it lists what is left to do, with **Show me** to jump to it. If some pages couldn't be read, the "I have looked at" box is now beside the button as well as in the list of pages. Ticking either one ticks both.

**The redactor remembers what doesn't need hiding.** It still hides anything it isn't sure of, but it can be told once instead of every time.

- Click **Show** on something it hid, and Case Desk offers **Always show it**, in every case, or **Just this case**.
- **Settings > Words the redactor leaves showing > Learn from blank forms** reads a client's blank forms and lists the wording in them that would be hidden. Untick anything that shouldn't be learned. Nothing is saved until you say so. Possible names, businesses and places start unticked, and a form that looks filled in is called out.
- Names and details saved on a case are always hidden, whatever is on the list, and so is anything that sounds like them. Phone numbers, long numbers, dates, email addresses and street addresses can't be added. A word that could be a name is still hidden where it is used as one.
- The list stays on this computer. **See the list** in Settings takes words off again.

**Scanned forms are read better.** The ruled lines of a form could touch a word and cost it a letter, or show up as a stray letter or "(unclear)". Case Desk now also reads those pages with the lines taken off, and keeps the better reading of each word.

- It never fills in a word by itself. If one still looks cut off, it stays as it was read and is marked, such as: capacit (unclear, maybe "capacity"). Check those against the original.
- Words already in a PDF are used as they are. Only pictures on the page are read, so the same words no longer turn up twice.
- Pages with ruled lines take about twice as long to read.

**Show me where.** On the redactor's check screen, click a marked word, or select any other word, then **Show me where**. The original opens at that page with the spot outlined. If the exact spot isn't known, such as for words typed in by hand, it opens the page and says so. Claude never gets these positions.

**Word copies.** If a PDF or picture that's ready to redact has a Word file with the same name, Case files points to it, because a Word file's words are exact.

**Witnesses, from the job that asks for them.** "Request witness details and willingness to participate" now has **Add witnesses**: type or paste one name on each line, with a phone number or email if there is one. Each gets their own list under Witnesses, below the employer rep. The job stays open, so more can be added as they come in.

- **In progress** on the same job says the employer has been asked. It stays near the top of the case, gets a chase date, and shows the witnesses so far. Marking it done then means the answers are in.

**Redacted and ignored files stay that way.**

- A file that was redacted could still show as "What is this?" until it was picked as a claim paper. Now a redacted file always shows as redacted.
- What you've said about a file, such as Ignore, now goes with it if the file is moved or the case folder is renamed or moved.
- **Ignore this folder**, under a folder in Case files, ignores everything in it, and anything new that goes in later. **Stop ignoring this folder** brings it back.

**A tidier row for each file.** The file's name has the full width, with its small buttons underneath.

**For an assistant:** there is a new line for `update.txt`. When you first read a file from `Claim files`, `Transcripts` or `Files for Claude`, say what it is in a few plain words: `about: 40112 claim file 1.docx | Questions the insurer wants answered`. Use the file's exact name and keep any codes. The person checks it first. The notes themselves aren't in `jobs.txt`.

## 3.28 (1 January 2027)

**A new choice for a file: "For Claude, redaction not required".** It's for blank forms and anything else with no private details. Open a case > **Case files** > **What is this?** or **Change**.

- Case Desk puts a copy in the shared folder, under `Files for Claude`. The file itself stays where it is and isn't changed.
- First it looks in the file for names and details it knows from the case. If it finds any, it shows them and offers **Redact it instead**. If it can't check the file, it says so. Either way, **Share it as it is** is still there.
- It only knows the names and details saved on the case, or found while redacting its other files. It can't spot someone it has never heard of.
- A name in the file's own name is left off the copy, which is called something like `40112 file 1.pdf`.
- **Change** takes the copy back out of the shared folder. If the file changes later, Case Desk says so and offers **Copy it again**.

**Ignore a file that isn't needed.** Click **Ignore** beside it in Case files. It drops out of the list, the counts and the reminders to redact. The file doesn't move. A folded line such as "4 files ignored" keeps them, each with **Bring back**.

**Discard a file or folder put in by mistake.** Click **Discard** beside a file, or **Discard this folder**. Empty folders now show in the list too.

- It moves into a **Discarded** folder inside the case folder. Nothing is deleted. If the name is taken there, both are kept.
- A folder with things in it asks first and lists what's inside.
- Discarded things sit in their own folded line. **Put back** returns each one to where it came from.
- If Claude has a copy, Case Desk says so and offers to take it back. Any copy left behind is listed in Case files with **Take it back**.
- The main case folder can't be discarded, and nothing in a Resources folder can.

**For an assistant:** `jobs.txt` lists these beside the case as "Other files you can see". Nothing in them is swapped for codes. If you see a real person's details in one, say so and don't repeat them.

## 3.27 (1 January 2027)

**Case files now shows every file in the case folder.** It looks in all the folders, including folders inside folders, and groups the files by folder. The list of what the case needs is still there, underneath.

- Each file says what it is, if its name or folder makes that clear, and whether it's **Ready to redact**. Click **Redact** beside it. This used to be only on the **Read the claim file** job, and only looked in the first instructions folder it found.
- If it isn't clear what a file is, Case Desk asks. Choose from **What is this?** and it remembers. **Change** is there if it gets one wrong.
- A file that's been redacted says so, with the name of the copy Claude has. It still counts as redacted if it's moved to another folder in the case.
- The folded line says how many are left, such as "8 to redact".
- Names like "Claim_Form" are now recognised, and so are documents added to the list by hand.
- If the case folder can't be found, Case Desk says so and offers **Set its folder**.

Nothing in the folders is moved, renamed or changed.

**Plainer words when Claude has made a file.** The note now says "Claude has finished a file", and the button says **Save to case folder**. Files saved through Case Desk show in **Case files** straight away.

**In Settings, Updates is now near the top**, before the client companies.

## 3.26 (1 January 2027)

**The redactor counts what it found and takes you there.**

- Each label above the document now has a count: **Hidden**, **Hidden, maybe a misspelling**, **You decide** and **Showing**.
- Click a label to jump to the first one. Click it again for the next. After the last one it goes back to the first.
- The count is every place in the document, so a name that's there three times counts as three. It goes down as things are decided.

**The button that said "Hide the details" now says "Redact".** The one beside a transcript, which said "Hide the names", says **Redact** too. They do the same jobs as before.

## 3.25 (1 January 2027)

**Case Desk can redact older Word files (.doc).** They now work the same way as .docx files, for both claim files and transcripts.

- Case Desk uses the Word on this computer to make a .docx copy, then reads that. It can take up to a minute. The copy is deleted straight after.
- The .doc file isn't changed. It's opened read-only with macros turned off, and nothing leaves the computer.
- If Word can't open a file, Case Desk says so and the file stays on the list, marked **Word couldn't open this**. The other files can still be redacted. Opening it in Word and saving it as a .docx in the same folder may work.

**Two new choices in the redactor: Employer Rep and PI Company Staff.**

- Each person gets their own code, such as `[REP-1]`, `[REP-2]` or `[STAFF-1]`. The codes change back to the right names.
- The employer contacts on a case are now listed as **Employer Rep** by themselves. They used to be "Other person".
- Changing what someone is in the list now changes their code. A file redacted before the change keeps its old code, and that still goes back to the right name.

**For an assistant:** `[REP-1]` is the employer's representative and `[STAFF-1]` is someone who works for the PI company. In a case that was redacted before 3.25, the same rep may be `[PERSON-1]` in an older file and `[REP-1]` in a newer one. If it matters, ask.

## 3.24 (1 January 2027)

**Case Desk stays on the taskbar.** It has its own button, with its own name and icon, the whole time it's running. Before, its window showed Microsoft Edge's icon, and closing the window left only the small icon near the clock.

- Closing the window with the X leaves the button on the taskbar. Click it to open Case Desk again.
- After the computer starts, the button is there without the window opening.
- To take the button off for now, right-click it and choose **Close window**. Reminders keep going, and the button comes back the next time Case Desk is opened.
- To keep it in one spot, right-click the button and choose **Pin to taskbar**. If an older Case Desk or Edge button was pinned, unpin that one first.

## 3.23 (1 January 2027)

**The step counts fill up like a progress bar.** A count such as "3 of 6 steps complete" now sits in a small box that fills with colour as steps are ticked off. Each person's list and the Case files list have one too. The rows are no taller.

**Case colours are clearer.**

- The colour at the top of a case now matches the step it's up to. Cases in the old job order that were up to Interviews showed a different colour.
- Case colours have changed, so they no longer match the "Not started", "Initial interview done", "Reclarifying" and "Complete" dots.
- Those dots are now labelled **Small numbers on interviews**. They only explain the small numbers on a case's Interviews step, not the colour of the case.

## 3.22 (1 January 2027)

**Each case has a Case files list.** It's one short list of the files the case needs, and which are done, for when the full job list is too much. It folds to one line, such as "5 of 13 done".

- It lists the instruction letter, claim form, each person's signed statement (and signed IPD in VIC), any documents listed on the case, the final report, run sheet and invoice.
- **In the case folder** means Case Desk found the file there. **Open** opens it. It says so if there's only a draft. Blank templates don't count.
- Being in the folder doesn't make a file done. Click the circle to tick it. It also ticks itself when its job is finished.
- **Not needed** takes a file off the list, and it can be put back. Type in the box at the bottom to add another file.
- Ticking a file doesn't tick any jobs, and nothing in the folder is changed.

**For an assistant:** the Case files list isn't in `jobs.txt`, so you can't see it or change it.

## 3.21 (1 January 2027)

**Shorter lists in a case.**

- Each section, and each person, folds down to one line, such as "4 of 12 steps complete". Click it to open it.
- An open list shows the next 5 jobs still to do. The rest, and the finished ones, are behind a line such as "11 more to do, 2 finished".
- The section with the next job starts open. After that, each one stays the way it was left for that case, until Case Desk is closed.
- **Outreach is now part of Interviews.** In a case still in the old order, the two sections are one, with one list for each person, from first contact to the signed statement. In the ten-step order, the people are under **Interviews** too. Ticks, bookings and times haven't changed.
- The old "Worker Outreach" jobs are now called "Worker Interview: first contact", and the same for the employer rep and witnesses. An update file that says "Outreach" still works.

## 3.20 (1 January 2027)

**Fixed: an open case no longer closes by itself.**

- Clicking outside the window, or highlighting text and letting go outside it, doesn't close anything. Use the X, a Close or Done button, or Esc.
- If something typed isn't saved yet, Esc asks before closing.
- When a job is opened from a case, then saved, chased, deleted or closed, Case Desk goes back to that case at the same spot. The same goes for Start timer and Undo.
- **Start timer** at the bottom of a case now asks what the work is right there, instead of going to the main page.
- If the cases were changed in another Case Desk window, the case opens again at the same spot after it reloads.
- Checks for email, calendar, reminders and Claude tasks leave an open case, and anything being typed, alone.

## 3.19 (1 January 2027)

**The jobs are in a new order, in ten steps:** File arrives, First contact, Witnesses, Book, Interview, Statement, Check evidence, Report, Send and finish, Close.

**Open cases don't change until the person says so.** On the Cases page, click **Check it**. It shows each open case's jobs now, beside the new order. Then choose **Use the new order** or **Keep the old order** for each one. Everything already ticked, booked or timed stays. New cases start in the new order.

**What's different:**

- **One next job.** Next items shows one job at the top and the next few under it. Later jobs are folded away. The case due first comes first.
- **Each person has their own track** through Book, Interview and Statement. Witnesses get the full list too.
- **Calls come before emails.** Call, then click **Log contact**. If there was no answer, the email job comes up. If they answered, it comes off. The employer doesn't wait for the worker.
- **Waiting or on hold?** Those jobs are skipped, and the next one that can be done comes up. Click **No reply yet** on a time that hasn't been agreed.
- **New jobs:** note the due date, check for a solicitor, tell the client about the witnesses, log the real interview times (ticks itself from the time records), make the transcript, hide the private details, start the chronology and background, answer the client's questions, close the case.
- **Change the order:** Next items > **Change the order**. Drag a job, or use Up and Down. It changes every case in the new order, and new ones too. A job can't go before one it can't be done without.

**For an assistant:** `jobs.txt` now gives the step a case is up to and its **Next job**, with the other jobs in order. Cases still in the old order show the old stage names. Update files work the same way as before.

## 3.18 (1 January 2027)

**Claude can leave tasks for Case Desk, including setting up interviews.** The person clicks **Check for Claude tasks** on the Cases page or Next items. They see each task in plain words, untick anything that isn't right, and click **Update Case Desk**. Nothing changes until they do.

**How an assistant does it:**

1. Read `jobs.txt` in the shared folder first.
2. Save `update.txt` there, like this:

       CASE DESK UPDATE
       case: 40112
       set up: Person 2 | 15/01/2027 10:30 am | teams | 90 minutes
       to-do: Ring the employer about the roster | due 18/01/2027
       END

3. Tell the person it's ready, and to click **Check for Claude tasks**.

- **set up:** starts setting up an interview. Say who (a Person number, "worker", "employer rep" or "witness"), then the date and time if known, then `teams`, `phone` or `in person`. It books the time and opens the steps from 3.17. The person makes the Teams meeting, or types the phone number, inside Case Desk. Don't send `booked` as well.
- **Keep names, phone numbers, email addresses and links out of the file.** Case Desk already has them.
- `jobs.txt` now lists **Interviews booked**, and whether each one is all set up.

**Old tasks don't pile up:**

- Once a task is accepted or skipped, it's cleared from the folder. Case Desk keeps a copy in "used" for 30 days, then deletes it.
- The same new task sent again isn't ticked, and says it was already dealt with.
- A task is marked as not used if its date has passed or the case is closed.
- If the file has sat there for 3 days or more, Case Desk says how old it is.
- An interview that still needs setting up stays on the list until it's finished, it's been held, or the case is closed.

**Fixed:** things waiting under "Ready for you to check", such as an email Claude had been asked to get ready, were forgotten when Case Desk restarted. They now stay until they're dealt with.

## 3.17 (1 January 2027)

**Setting up an interview is now the same steps every time, whether it's on Teams, by phone or in person. Then Case Desk cross-checks it.** Book the time and the steps open. They're also under **Set up interview** on a booked interview.

1. **When:** the date, time and length from the booking.
2. **Teams, phone or in person:** the only part that differs.
   - **Teams:** choose which Outlook account it goes from. The account for that client company is suggested. Check the person's email address, then click **Open the invitation in Outlook**. It opens filled in. In Outlook, click **Teams Meeting**, then **Send**. Back in Case Desk, click **I've sent it**, and Case Desk picks up the link by itself.
   - **Phone:** type their number.
   - **In person:** type the address.
3. **Your calendar:** a Teams invitation is already in that Outlook account's calendar. For the others, this opens Google Calendar filled in.
4. **Confirmation:** writes the email with the date, the time, and the link, number or address in it.
5. **Cross-check:** reads the meeting back from the Outlook calendar and compares it with the booking. It checks that the Teams link is there, the date and time match, the right person is invited, they haven't said no, and the invitation was sent. For a phone interview it checks the date, the time and the number.

- **It isn't "All set up" until nothing is wrong.** If something can't be checked, it says "Couldn't check", never that it's fine.
- **It checks again every 15 minutes** while Case Desk and Outlook are open. If a link disappears or a time changes, it goes to the top of **Next items** and says what's wrong.
- **Case Desk keeps its own copy of the link.** If the link goes missing from the meeting, copy it back from there.
- **New time?** Change it in the booking, then in the Outlook meeting, and click **Send Update**. Case Desk checks that the two match.
- **Already sent an invitation from Outlook?** Open **Set up interview**, choose the account, put in the person's address and click **I've sent it**. Case Desk finds it by its time.
- **What the other person sees:** the title is "Interview" and the case number. There is nothing about the claim, and the worker's name isn't shown to anyone else.
- **Case Desk never sends the invitation.** It only opens it. It needs classic Outlook to be open.
- **No Teams button in Outlook?** The same page has another way: it opens Teams with the meeting filled in, and finds the link in whatever is pasted back.

## 3.16 (30 December 2026)

**An email can be saved as a PDF.** Open it on the Email page and click **Save as PDF**. Case Desk suggests the received folder, such as **02 Received**, and a name like "40112 – Email – Employer – Roster". Check both, then save.

- **The PDF has** who sent it, who it went to, when (Brisbane time), the names of its attachments, and the whole message.
- **Attachments aren't inside the PDF.** Tick any that are needed and they save at the same time.
- **The name uses a role,** such as Worker, Employer or Witness, and leaves out the worker's name. If Case Desk can't tell who sent it, it says Sender. Change it if it isn't right.
- **Pictures the email would fetch from the internet aren't loaded,** so the sender can't tell it was saved. Pictures inside the email are kept.
- It works for emails in the Email page's list, so not for ones the person sent. For those, open the email in Outlook, then **File > Print > Microsoft Print to PDF**.
- It's made on this computer by Microsoft Edge, with classic Outlook open. The email isn't changed, and no time is added.

## 3.15 (30 December 2026)

**Case Desk spots your own invoices and offers to file them.** When you email yourself an invoice, it's tagged **Your invoice** on the Email page. Case Desk finds the case from the PO on it. Click **Save this invoice**, check the case, then save. It suggests the case's sent folder, such as **05 Sent**.

- **It never saves by itself.** The case and folder can both be changed first.
- **It looks for the PO** in the email's subject and message, the file's name, then inside the PDF.
- **If the PO is missing, matches no case, or matches more than one,** Case Desk says so and asks for the case.
- **To set it up,** put the name of your invoicing service in **Settings > What you send invoices through**, so its emails are recognised. Invoices sent from your own address are recognised without that.
- **The email's subject needs the word "invoice"** (or "INV" and a number), and the invoice has to be attached, not a link.
- **Reading inside the PDF uses the page reader,** the same one-time download as for claim files. Case Desk offers it if it's needed.
- Classic Outlook has to be open. The invoice is read on this computer only, its words aren't kept, and no time is added to the run sheet.

## 3.14 (30 December 2026)

**Blank templates are copied into each new case.** When Case Desk makes a case folder, it copies the client's blank templates into **00 Templates** and names them with the case number, such as "40112 – IPD".

- **For a case that already has a folder,** open the case, then **Edit case details > Copy the blank templates into it**. It's also in **Make a document**.
- **Nothing is replaced.** A template that's already in the case is left alone, even if it's been filled in. The masters in `Resources\Templates` are only read, never changed.

**Statements sent back** by the worker, a witness or an employer contact are now suggested for the statements folder, if the file name shows it's a statement. If the name fits two folders, Case Desk asks. A signed IPD still goes in Received.

## 3.13 (30 December 2026)

**Case Desk suggests a folder for each attachment.** It goes by the file's name, and the folder can be changed before saving.

- **If it isn't clear where a file goes, Case Desk asks.** The save button waits until every ticked file has a folder.
- **Each client company has its own list,** because they don't all send the same papers. It's in **Settings > Where attachments go**. A company with no list is asked about every file until someone makes one there or clicks **Make a list** in the email.
- **If all the cases so far are for one company,** that company starts with the usual list, shown below. If they're for more than one, choose **Make a list > Fill in the usual list** for the one it suits.
- **Anything from the worker, a witness or an employer contact** is suggested for the "anything later" folder, whatever it's called.

The usual list. The words are what Case Desk looks for in the file's name:

    00 Case Notes: run, run sheet, record of conversation, case notes
    01 Instructions: PI letter, instructions, referral, claim form, medical certificate, certificate of capacity, checklist, EmpReq, allegations, contractor questions, privacy policy
    02 Received: signed IPD, email, anything later
    03 Statements: IPD, statement, question sheet, interview questions, interview, transcript, recording
    04 Report: Rep, report

**New case folders** now start with 00 Case Notes, 00 Templates, 01 Instructions, 02 Received, 03 Statements, 04 Report and 05 Sent. If a different list is saved in **Settings > Case folders**, or most cases already use other folders, those are used instead.

**Templates** come from the client's own `Resources\Templates` folder first, not from copies inside a case folder.

## 3.12 (30 December 2026)

**Each attachment can go to its own folder.** When you read an email, every ticked file has a folder beside it.

- **Folder for all the files** at the top sets them all. Then change the folder beside any file that belongs somewhere else, such as a report or a statement. Changing the top one again sets them all again.
- **One click still saves everything.** The button lists how many files go to each folder, and afterwards Case Desk says where each one went.

## 3.11 (30 December 2026)

**Saved attachments always keep their original file names.** The option to take the worker's name out of a file name is gone. A file still gets a number if a different one with the same name is already there, and nothing is ever replaced.

## 3.10 (30 December 2026)

**Marking an email done closes it.** Click **Mark done** while reading an email, and it closes and goes back to the Email page. **Undo** brings it back to the list.

**Clearer wording when saving attachments.** Taking the worker's name out changes the file name only. The saved file keeps all its details, so use **Redact** before Claude helps with it.

## 3.9 (30 December 2026)

**Read an email in Case Desk and save its attachments in one click.** It works for any account checked through classic Outlook, while Outlook is open.

- **On the Email page, click an email's subject.** It opens with its message and attachments. **Has attachments** shows which ones have files.
- **Every file is ticked.** Logos and pictures that are part of the message are kept apart and not ticked. Neither are files that can run a program.
- **The button says where they're going,** such as "Save 3 files to 40112, 01 Instructions". Change the case or folder above it. If the email isn't matched to a case, choose one first.
- **Which folder:** the first papers for a case go in its Instructions folder, and anything after that goes in Received.
- **If the case has no folders,** click **Create the folders now**. Case Desk makes them and then finishes the save.
- **Nothing is replaced.** If the same file is already there, Case Desk says so. A different file with the same name gets a number.
- **The worker's name in a file name** is taken out unless you untick that.
- **Afterwards** it lists what was saved and where, with **Open folder**. If a file doesn't save, it says why and offers **Try again** and **Save as**.
- **The email is marked as saved** in Case Desk, so it isn't done twice.

**Privacy:** the message and files stay on the computer. They never go in `jobs.txt` or the folder shared with Claude, and claim files still go through **Redact** first. Case Desk doesn't send, delete or change emails, and saving adds no time to the run sheet.

**Also in this version**

- **"Checking your emails"** shows on the Email page while they load after an update or a restart. If they can't be read, the page says why.
- **An account that's in both Gmail and Outlook** shows each email once. Outlook is used while it's open, and Gmail when it's closed. What was marked done stays done.

## 3.8 (30 December 2026)

**The Email page says when an address isn't being checked.** An address added only to send from is never read, so its emails don't show. The Email page and Settings now say so, with **Check it with Outlook** beside it.

- Open classic Outlook first and leave it open, then click **Check it with Outlook** and **Use this one**.
- If the address isn't in Outlook on that computer, Case Desk says so.
- **Just add an address** in Settings is now called **Add an address to send from only**.

## 3.7 (30 December 2026)

**Fixes the update that said "could not be built on this computer".** Versions 3.3 to 3.6 had a line that Windows wouldn't accept, so they couldn't be installed. Nothing was changed on computers that tried. This version has everything from those versions in it, so read those entries too.

If an update can't be built again, Case Desk now says why, so it can be fixed quickly.

## 3.6 (30 December 2026)

**More than one employer contact.** For when someone is filling in for the usual contact, or two people look after a case.

- **Add them** in **Edit case details**: click **Add another employer contact** under the main one, then type their name and email. New cases have it too. There's also a place for the main contact's email.
- **The case still has one set of employer jobs and documents.** Nothing is doubled up.
- **Employer emails greet everyone**, such as "Hi Mia and Theo". The main contact goes in **To** and the others in **Cc**. That covers the initial contact, witness requests, interview times and every chaser.
- **Open in email** fills in both. If you paste the email yourself, use **Copy To** and **Copy Cc**.
- **Emails to the worker and witnesses never include them.**
- **A reply from any of them** counts as the employer's reply.
- **When the usual contact is back**, untick **Include them in employer emails**. Their details stay, ready for next time. To remove someone, clear their name.
- **Their names are hidden** in claim files, transcripts and the job list, like everyone else's.

Cases without extra contacts work the way they did before.

**For the AI assistant:** `jobs.txt` has a line such as `Employer emails: greet Person 2 and Contact 1. To Person 2, the rest in Cc` when a case has more than one. Write one email to all of them, not one each. You can't add or change contacts, because Case Desk never shows you their names. Tell the person to use **Edit case details**.

## 3.5 (30 December 2026)

**Closed cases come out of the backup after a month.** This replaces what 3.4 says about older backups keeping every file.

- **Close the case** in Case Desk when it's finished. Its files stay in the backup for one month from that day. Open cases always stay in.
- **The next backup after that** leaves the case's files out. Once the new backup is complete and checked, Case Desk also takes them out of every older backup on that drive, for good.
- **You see it first.** Case Desk lists the cases that are coming out before it takes them out. **Keep it** leaves one in, and you can change that later under **More**.
- **Only the backup changes.** The files on the computer stay where they are. The case's details in Case Desk stay too, including its times.
- **If there's more than one backup drive**, each one is cleared the next time it's used.
- **Reopen a case** and its files go back in the next backup.
- Case Desk can only do this for cases it has, so files from old jobs that were never added stay in the backup.

**For the AI assistant:** if someone asks why a closed case isn't in the backup, this is why. You can't take a case out or keep one in for them.

## 3.4 (30 December 2026)

**One backup for everything.** The weekly reminder's button is now **Back up now**. It copies the cases in Case Desk and all the case files onto an external drive, in case the computer's hard drive fails.

- **The first time**, plug in an external drive or USB stick, choose it, and make up a password. The backup is locked, so nobody can read it without that password. **Write the password down and keep it away from the drive, because nobody can recover it.**
- **After that**, plug the drive in and click **Back up now**. It doesn't ask for the password again on the same computer, and it copies only what's new or changed. Keep working while it runs.
- **Older backups stay as they are.** If a file is deleted or damaged later, the earlier backups still have the good one.
- **It says if anything was missed**, such as a file open in Word, and keeps the last backup's copy of it. Close the file and click **Back up again**. Each new copy is read back to make sure it's good.
- **It won't use** a cloud or network drive, or another part of the computer's own hard drive.
- **To get things back:** Settings > **Restore a backup**. Files always go into a new folder, so nothing in the case folders is replaced. Restoring the cases replaces the ones showing in Case Desk. This works on a new computer too, with the password.
- **Under More**, check the whole backup, test the password, change it, or choose the folder that holds the case files.
- **No drive handy?** **Back up only the cases** saves the cases to Downloads, the way it did before. Older .casedesk files still work.

**Afterwards,** unplug the drive and keep it somewhere away from the computer.

**For the AI assistant:** you can't start or restore a backup, so tell the person which buttons to click. Never ask for the backup password. Because older backups keep every file, deleting a case file from the computer doesn't delete it from the drive.

## 3.3 (30 December 2026)

**Claim files for Claude.** Case Desk can now read a claim file, hide the private details and give Claude a safe copy, so it can help write the interview questions.

- **Save the claim files** in the case's instructions folder. Case Desk looks there about every 20 seconds, and the **Read the claim file** job shows how many are new. **Check for files** looks straight away.
- **Click Redact now.** Nothing starts until you do. Case Desk reads the file on this computer, including scans and photos. The first time, it downloads a small page reader (8 MB), and the name finder (about 125 MB) if it isn't there yet.
- **Look at the pages it lists.** It says which pages it couldn't read, or found hard to read, and shows you each one. You can't save until you tick that you've looked. Handwriting usually can't be read, so type in anything important.
- **Hide the details, read it through, then Save for Claude.** Only the words go in the copy, with nothing hidden underneath. The file itself never changes and is never sent.
- **Companies show by what they are:** `[PI COMPANY]`, `[INSURANCE COMPANY]`, `[LAW FIRM]` and `[MEDICAL CLINIC]`. A second insurer is `[INSURANCE COMPANY 2]`. `[INSURANCE COMPANY - ALT1]` is the same insurer with its name written another way. Transcripts use these now too.
- **Files that arrive later** show as new, even after the reading job is done. **Not needed** sets one aside, and **Take it back** moves a copy out of Claude's folder.
- **What it reads:** PDF, Word (.docx), text files and pictures (JPG, PNG, WebP, BMP, GIF). For anything else, open it and print it to PDF. It also says when a PDF is locked, damaged or has other files attached inside it.

**Invoices:** if you send them through a service, put its name in **Settings**, and it shows on the invoice job.

**For the AI assistant:** the hidden copies are in the `Claim files` folder, named like `40112 claim file 1.docx`, and `jobs.txt` lists the ones that are ready. `hide: claim file` opens the claim files so the person can do one. For interview questions, start from that case's claim files, use plain, simple English and give the page each question comes from. "(unclear)" and "could not be read" mean something is missing, so ask.

## 3.2 (30 December 2026)

**Create case folder.** This is a new first job on every case, before **Read the claim file**. Cases that are still being set up and have no folder get it too.

- **Create it** makes a folder named with the case number, beside that company's other cases, with the usual folders inside.
- **The first time**, Case Desk asks where it goes and which folders to put inside. It suggests the ones already used in other cases. After that, one click does it.
- **Leave names out of the folder name.** Case Desk takes the worker's name out if it's part of the case number.
- **If there's already a folder** for that number, Case Desk offers to use it. It never renames, moves or replaces anything.
- **Then save the claim files** in the instructions folder. The **Read the claim file** job says which folder that is, and **Open the folder** goes straight to it.
- Change the list of folders any time in **Settings > Case folders**.

**Set up the case folder and run sheet** is now **Set up the run sheet**, because the folder has its own job.

**For the AI assistant:** a new line, `case folders: Instructions | Received | Statements`, sets the folders made inside each new case. Always send the whole list, in order. It doesn't need a case. Send it only if they ask.

## 3.1 (30 December 2026)

**Adding witnesses is simpler.** The Outreach stage used to have one Witness Outreach job for all of them. Now it has an **Add witness** button.

- **To add one:** open the case > **Outreach** > **Add witness**, and type their name and contact details. Their own list appears under their name. It starts with Witness Outreach and the interview time, and the rest is in the Interviews stage.
- **Add witness** then sits below them for the next one. If a case has no witnesses, leave it.
- **Don't know their name yet?** Put their job, such as "Site supervisor", and change it later with **Edit**.
- **Waiting on the employer:** if the witness details haven't come back, that witness's outreach waits for them. When you mark the details as received, Case Desk offers **Add witness**.
- The same button is still in the Interviews stage.

**Cases already open:** witnesses already added stay as they are. The old shared Witness Outreach job goes if it wasn't done, and stays if it was.

**For the AI assistant:** the line hasn't changed: `interview: Site supervisor | witness`, one line for each witness. It now adds their outreach job too.

## 3.0 (30 December 2026)

**Final check before sending.** This is a new job just before the upload. Cases already open get it too.

- **Case Desk checks:** whether anyone is still going, what's open on the documents, allegations and conflicts lists, run sheet lines with no start or finish, times that overlap, whether the hours on the invoice match the run sheet, and whether everything on the upload list is ticked.
- **You tick:** the things only a person can check, such as spelling, notes left in, and paragraph numbers. If a statement is signed after you ticked the paragraph numbers, that tick comes off.
- **Each client's own checks** can be added in that company's settings.
- **Add the upload time** puts the last line on the run sheet. Copy the run sheet again afterwards.

**Upload list with letters.** Attachments are lettered in order. Reports, run sheets, invoices and signed IPDs go as their own files. **Up** moves one, **Own file** or **Attach** switches it, and **Copy the attachment list** copies the letters for the report.

**Can't make the deadline** is a button on the case. It adds a job to tell the client today, and jobs to write and send a short interim report. The deadline itself doesn't change.

**The client wants changes** shows once the report has been sent, even if the case is closed. Each change becomes a job. You can also keep them as checks for that client's next report.

**Two deadlines.** A case can have the insurer's date beside the client's. Everything still works to the client's date.

**Days off.** Add them in **Settings > Days off**. New chase dates skip them, they show in Meetings & Deadlines, and Case Desk warns you if you book an interview on one.

**For the AI assistant:** new lines, all in `jobs.txt`:

- `deadline: 20/01/2027 | insurer 25/01/2027`. Leave out either one.
- `interim report: the reason | by 20/01/2027`, only when they say the deadline can't be met. Never suggest an extension.
- `upload list: Medical certificate | Roster`
- `invoice: 12.5 hours`, so Case Desk can compare it with the run sheet.
- `checked: Spelling is checked`, using the exact words of a check from `jobs.txt`, and only when they say they've done it.
- `client changes: Add the dates to the summary | Shorten the background`
- `days off: 21/01/2027 to 23/01/2027 | away`. It doesn't need a case.
- `jobs.txt` lists what's still open on the final check once a case is up to the report.

## 2.9 (30 December 2026)

**Documents, allegations and conflicts.** Each case has a list of each, under the stages.

- **Documents:** not asked for yet, asked for, received, or not available and why. **Asked for** also adds it to the people you're waiting on, with a chase date. Ticking either one ticks both.
- **Allegations:** something the worker says happened, who it still has to be put to, and who has answered. The interview window lists the ones to put to that person. If someone has already been interviewed, a follow-up button shows beside their name.
- **Conflicts:** what each account says and where. Case Desk never says which one is right.
- Anything still open shows under **For the report** in the evidence check and the final report.

**Settings for each client company.** Go to **Settings > Client companies**, or **Edit case details** on a case. Each company can have its own chase days, charging blocks, usual minutes for a call or email, hours limit, extra jobs on every new case, and name for where finished files go.

**Charged time is separate from real time.** Choose the block, such as 6 minutes, and Case Desk rounds each line up to it. The real start, finish and minutes never change. **Copy for invoice** uses the charged time.

**Run sheet in the client's own layout.** Copy the row of headings from their form and paste it into the company's settings. Check that each heading has the right information beside it. After that, **Copy for their form** gives you lines you can paste straight in, and their form keeps its logo and totals.

**Time lines** can have kilometres, can show as 0:00 when they aren't charged, and can be changed after you save them. With an hours limit set, Case Desk shows how much is used and warns you from 80%.

**For the AI assistant:** new lines, all in `jobs.txt`:

- `document: Payslips | from Contact 1 | asked 15/01/2027 | chase 20/01/2027`. Or end it with `received` or `not available: the reason`.
- `allegation: the lifting gear was broken | ask: Person 2, employer rep`, then `| answered: Person 2`. Keep it short, and use roles.
- `conflict: the day it happened | the worker says Monday | the incident report says Tuesday`, then `| explained` once it's in the report. Never say who is right.
- `client settings: chase after 4 days, charge in 6 minute blocks, limit 20 hours, upload to SharePoint`. It applies to every case for that client.
- `time` can also have `42 km` and `not charged`. Don't round the times. Case Desk does that.
- `jobs.txt` lists the documents, allegations and conflicts with names taken out. For conflicts it shows only what they're about.

## 2.8 (30 December 2026)

**More than one email account.** If a client company gives you your own address there, add it under **Settings > Email** and choose the company. You can keep several.

- **Outlook:** click **Use Outlook** and pick the account. It needs no password. It works with classic Outlook, on the same computer, while Outlook is open. The new Outlook can't be read by other programs.
- **Gmail:** each Gmail account needs its own app password, as before. The one you already have stays connected.
- **Just add an address** is for an account Case Desk can't check. It still tells you when to send from it.

Case Desk only looks at who sent each email, the subject and the time. It doesn't read or send emails. Outlook may ask whether to allow it.

**Send from the right address.** Chase messages, interview confirmations and template emails now say which address to use for that client, and templates put it in the investigator's email blank. **Open in email** still opens your usual email program, so check the From line before sending.

**Emails find their case more often.** If an email could be about cases for two companies, the account it came to settles it. **Open in Outlook** or **Open in Gmail** goes to the right place.

**For the AI assistant:** `send from: name@company.example`, under a `case` line, sets the person's own address for that case's client. Only send one they gave you. `jobs.txt` says **Send emails from: my address at that client** on cases that have one, without showing the address. Remind them of it when you write an email.

## 2.7 (30 December 2026)

**Case questions.** A case now asks its state, physical or mental health, cross-border or not, and employee, contractor or sole trader. The answers add the right jobs and reminders, and you can change them later under **Edit case details**. Finished jobs stay ticked.

- **Contractor or sole trader:** jobs for pay and invoice records from both sides, and a reminder to add those questions.
- **Mental health in Victoria:** the worker's interview checklist adds the same-sex interviewer, the support person and their rights. It warns you past 4 hours.
- **Solicitor:** contact jobs go to the solicitor, not the worker. If one turns up part way through, Case Desk adds a job to tell the client.

**Log contact.** Click it beside a person, then click what happened: no answer, left a message, spoke, text, email or replied. It counts your tries and can add the minutes to the run sheet. If someone doesn't answer, there's a job to tell the client by the 48-hour mark. **Couldn't reach them** is under **Said no**.

**Bookings** now take in person (with an address), written questions, how long it will take, a support person, an interpreter and under 18. Each one adds its own jobs or checks. **Called off** takes the time off and keeps what's ready.

**A few questions by email.** After an interview you can pick this instead of a follow-up. The statement waits for the answers.

**No initial report, unless the client wants one.** That stage is now **Evidence check**, then **Follow up anything missing or unclear**. Tick **This client wants an initial report** on a case to bring it back. New cases for that client get it too. Open cases change over by themselves, and any initial report already written stays.

**For the AI assistant:** new lines, all in `jobs.txt`:

- `case details: VIC, mental health, cross-border, contractor, solicitor`. Also `not cross-border`, `employee`, `sole trader`, `no solicitor`, `initial report` and `no initial report`. `jobs.txt` shows which ones aren't set yet, so ask about those once.
- `contact: Person 2 | left a message | 15/01/2027 10:05 am | 3 minutes`. Leave the minutes out unless they gave them.
- `can't reach: Person 2`, `called off: Person 2`, `interpreter: Person 2 | language`, `support: Person 2 | who`, `under 18: Person 2`.
- `booked` can also end with `in person` or `written`, and a length such as `90 minutes`.
- `follow-up: CODE | by email` is for a few questions by email.

## 2.6 (30 December 2026)

**Everything runs on Brisbane time**, whatever the computer is set to.

- **Clocks** at the top of every page show the time in Brisbane, NSW and VIC, and how far ahead they are.
- **Interviews** for someone in another state show their time as well, when you book it, in Meetings & Deadlines and when you click the interview.
- **Daylight saving** starting or ending shows in Meetings & Deadlines from 2 weeks before.

**On hold.** For someone who isn't sure, wants advice first or is away, click **On hold** beside their name, and say why and when to check back. Their jobs and reminders stop, a booked time comes off, and finished jobs stay ticked. **Start again** picks up where things were.

**Said no** now asks for the reason. If they change their mind, **They've agreed now** brings their jobs back. The report stages list everyone who said no, is on hold or didn't sign, and why.

**Every step to a signed statement.** The draft goes to them to check, their changes come back and go in, then the final goes out to sign and the signed copy goes to the client. The worker's draft still goes to the client first. **More changes** does another round. **Won't sign** finishes it unsigned with their reason. Later steps stay folded away until they're needed.

**Dates and warnings.**

- **VIC:** Case Desk warns you if the signed IPD isn't back before the interview, and asks before you join or tick it complete.
- **NSW:** there's a job to check that the claimant has been sent notice of the interview. Case Desk works out the earliest date, 5 working days later, and warns you if the booking is sooner. After the interview, there's a job to give them their copy within 10 working days.
- **Add time** takes a start and finish and works out the minutes. It tells you if the times overlap with other work.

**For the AI assistant:** `jobs.txt` has the new lines. Read it again before you reply. In short:

- `on hold: Person 2 | reason | check 15/01/2027`, `resume: Person 2`, `said no: Person 2 | reason`. Not sure is on hold, not a no. If you're not told which, ask.
- `more changes: Person 2` and `won't sign: Person 2 | their exact reason`.
- `notice sent: 08/01/2027` is for NSW only.
- `chased: CODE | chase 15/01/2027` when they've asked again for something. `not done: CODE` puts a finished job back.
- `time: Phone call | 15/01/2027 | 10:05 am to 10:20 am | what it was` goes on the run sheet. Only send a start and finish they gave you. Never guess or round.
- `booked` can end with `phone` or `video`. All times are Brisbane time. If they give you a time in another state's time, don't convert it. Write it as `10:30 am VIC time` and Case Desk works it out.

## 2.5 (30 December 2026)

**Version checks happen by themselves.**

- **Case Desk:** it looks for a new version when it starts and every 3 hours. When there is one, a message pops up near the clock once a day in working hours, and **Update now** shows at the top of every page. Nothing installs until that's clicked.
- **Vibe:** Case Desk checks that Vibe is new enough and set up to tell speakers apart. If something's missing, it says what to do before a recording is waiting. **Not now** hides the message. Settings shows how things stand.
- It can only check while its icon is showing near the clock.

**For the AI assistant:** they no longer need to check for updates by hand. This version still has to be installed the old way: **Settings > Check for updates > Update now**.

## 2.4 (30 December 2026)

**Transcribe a recording with Vibe.** Click **Transcribe a recording** on the case, pick the recording, and Case Desk gets Vibe to type it up. Or just ask Claude.

- Vibe runs on your computer only, and the recording never goes to the internet. You can keep working while it runs.
- When it's done, Case Desk plays back who said what and asks who each speaker is, such as Investigator or Worker (Claimant in NSW). Those names are used all the way through.
- The transcript saves as a Word file in the case folder with "transcript" in its name, then **Hide the names** opens straight away. The recording and the transcript never change.
- It needs Vibe 3.1.11 or newer. **Once only, in Vibe:** turn on **Recognize speakers** and transcribe something short, so it downloads what it needs to tell people apart.
- Try a short recording first. It's typed up by computer, so check it against the recording. Speakers can get mixed up when people talk over each other.

**Job titles are hidden too, when they belong to one person.** Claude sees whose title it is but not what it is, such as `[JOB TITLE - WITNESS 1]`. Titles for a group, such as "the forklift drivers", stay as they are.

- If Case Desk can't tell whose title it is, it asks beside the transcript under **Whose job title is it?** Pick the person, **Someone not named**, or **General, leave it in**.
- The real titles go back in when the finished statement is filed, the same as names.

**For the AI assistant:**

- New line for `update.txt`: `transcribe: recording`, after the `case:` line. Case Desk opens the list of recordings for them to pick from. You never see or hear the recording.
- `[JOB TITLE - WITNESS 1]` is the job title of `[WITNESS-1]`. A second title, or another way it was said, is `[JOB TITLE 2 - WITNESS 1]`. If there's a `[JOB TITLE - PERSON 3]` but no `[PERSON-3]`, nobody named that person. Copy every code exactly and never swap one for another.
- **Ask if you're unsure.** If it matters to the statement and you can't tell who a job title belongs to, or how they relate to the worker, ask before you write it. Ask for the relationship, such as "the worker's supervisor", never the real title or name.

## 2.3 (30 December 2026)

**Just ask Claude.** Say what you need in plain words, such as "get the first email ready for the worker in 40112". Claude passes it to Case Desk without needing any names, Case Desk puts the real details in on your computer, and you check it. The new buttons do the same jobs without Claude.

- **Emails and documents from the client's own templates.** Case Desk finds the Templates folder near the case, fills in the blanks in square brackets that it knows, and asks for the rest. Emails are ready to check and copy into Gmail. Documents save to the case folder. The templates never change, and each client company can have its own folder. Buttons: **Write it** on some jobs, and **Make a document** on the case.
- **Putting files away.** Files Claude makes, and files in Downloads, can be moved into the right case folder. Nothing moves until you click, nothing is written over, and **Put it back** undoes it. Button: **Put a file away** on the case.
- **Transcripts for Claude.** Case Desk hides the names in a transcript on your computer. You read and check it, and only the hidden copy goes in the folder Claude can see. When the finished statement comes back, Case Desk puts the real names in and files it. Button: **Claude**, then **Transcripts for Claude**.
- **One download.** The first time you hide names, Case Desk downloads a name finder of about 125 MB. It runs on your computer, and later updates stay small.
- It can miss things, especially details that point to someone without naming them, so always read a transcript through before saving it for Claude.

**For the AI assistant:** `jobs.txt` now lists the template names and has the exact form for three new lines. Made-up examples:

    CASE DESK UPDATE
    case: 40112
    write: Email, Employer, Approach Witnesses | for: employer rep | Witness Name and Position: Person 3, Foreman; Person 4, Driver
    file: payslip | folder: Medical
    hide: transcript
    END

- `write` gets an email or document ready, `file` puts something from Downloads in the case's folder, and `hide` opens the transcripts so names can be hidden.
- The shared folder has two new folders. `Transcripts` holds hidden transcripts for you to read. `To file` is where you save files for a case, such as `To file\40112\Statements\Statement.docx`, with no real names in the file name.
- Keep every code in a transcript, such as `[WORKER-1]`, exactly as written.
- You still can't see the case folders. Don't ask to be connected to them.

## 2.2 (30 December 2026)

- **Choose where the shared Claude folder goes.** Click **Claude**, then **Change the folder**, type the address, such as `C:\PIWORK\Case Desk and Claude`, and click **Move it here**. It can be changed at any time, or chosen before the folder is first set up.
- Everything already in the old folder moves across and nothing is overwritten. Case Desk remembers the choice through updates.
- **After moving it, connect the new folder in the Claude desktop app.** Connect only that folder, not the one it sits in, because Claude can read everything in a folder it's connected to.
- If the chosen folder already has other things in it, Case Desk makes a "Case Desk and Claude" folder inside it and uses that.
- The shared folder doesn't show up when adding cases from folders.

## 2.1 (30 December 2026)

- **Start timer on each job:** in Next items, on the case, and in the interview window. One click starts the timer with the case, the type of work and the job already filled in. The job shows "Timer on" while it runs. Click **Stop and save** in the green bar when finished, and it goes on the case for the run sheet.
- Only one job can be timed at a time. Starting another offers **Stop and save** for the first.
- The timer bar at the top still works for anything that isn't on the list. **Start timer** at the bottom of a case fills in the case for you.

## 2.0 (30 December 2026)

**First contact now has every step, for the worker (claimant in NSW) and the employer.** The Outreach stage is grouped by person.

- **Worker or claimant:**
  1. Send the initial contact email, using the client's template.
  2. Worker Outreach or Claimant Outreach. This is the phone call to arrange the interview.
  3. Set up the Teams meeting, only if they want video. Click **Not needed** if they don't. Booking the interview as a phone call takes it off too.
  4. Send the interview confirmation email.
  5. Email the IPD document, then wait for it to come back signed. These two show for VIC cases, and for cases with no state set.
- **Employer:** the same steps. They start with waiting for the templates and documents from the client.
- **Witnesses:** "Request witness details and willingness to participate" is its own email to the employer. Case Desk then waits for the employer's reply, and Witness Outreach follows. The job says which template to use: Approach Witnesses after speaking to them, or Potential Witnesses (Short) if not.
- **Extra witnesses:** if more come up later, open Interviews and click **Ask the employer for more**. It adds the request, using the Approach Additional Witnesses template, and the wait for a reply.
- **Interview checklist:** the Teams link, the confirmation and the signed IPD are the same as the jobs, so ticking one ticks the other. A new interview time brings the confirmation email back.
- The meeting link page now opens Teams. Google Meet links still work.
- **Open cases** get the new jobs once and keep everything already there. If the employer has already been phoned, the first email isn't added. A finished Outreach stage isn't changed.

## 1.9 (30 December 2026)

**The usual jobs on a case now follow the full step-by-step.** New cases get all of them. Open cases get the ones they're missing the first time 1.9 opens, and keep everything already ticked, added or booked.

- **Initial setup:** read the claim file, check for a conflict of interest and accept the case, set up the case folder and run sheet.
- **Outreach:** Employer Rep Outreach, Witness Outreach, the initial contact email to the worker, and Worker Outreach. The email and Employer Rep Outreach are due 48 hours after the date the case arrived. If the state is NSW, "worker" shows as "claimant".
- **Interviews:** each person has their own list: questions, interview, statement, signed statement. A case starts with the worker/claimant and the employer rep.
  - **Worker/claimant:** the draft statement goes to the client before it's signed.
  - **Employer rep:** the statement is optional. Click **Not needed** beside it. **Add it back** undoes that.
  - **Witnesses:** click **Add a witness** for each one. If there are none, leave it, and nothing is held up.
  - **Said no:** click this if someone won't be interviewed. It adds two jobs: get the refusal in writing, then tell the client.
  - **Edit** beside a name changes the name, contact details, or whether they are the worker, employer rep or a witness.
- **Initial report:** "Check the evidence" comes before writing the report.
- **Finalise:** send the final report, finish the run sheet, finish the invoice, list the documents for Hightail, upload to Hightail, notify the client. **Documents for Hightail** is a tick list in the same stage. Case Desk doesn't send anything to Hightail itself. Click a job's name to reword it for a client who uses something else.
- **Worker's solicitor:** a new box in the case details. When it's filled in, the case and the worker's jobs say to contact only the solicitor.
- **Two days early:** a case with a final deadline shows the date to finish interviews and documents by, 2 days before it.
- **VIC cases:** "Signed IPD back" is on the checklist for getting an interview ready.
- **What open cases don't get:** a stage that's already complete isn't changed, and jobs added to open cases have no 48-hour date. Anyone added to interview earlier who isn't the worker or the employer contact shows under "Other people". Click **Edit** to mark them as a witness. If one of them is the employer rep, mark them as that and click **Remove** on the extra "Employer rep".

**For the AI assistant:** two additions to the update format. `interview: the site supervisor | witness` says who the person is (worker, employer rep or witness). `no statement: CODE` is for an employer rep's statement that isn't needed. Case Desk has no job for deleting records, on purpose.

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
