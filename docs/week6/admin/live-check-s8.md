# S8 live check: every admin screen against the running API

Run on 2026-12-14 on the developer machine, set up as in [the S7 check](live-check-s7.md). The API (`https://localhost:7245`) and the admin panel (`https://localhost:7249`) ran in Development against a throwaway database, `ApexPostDb_AdminLive`, which was created from the migrations, started empty and was dropped afterwards. The admin account `live.admin` had a throwaway password and the API a throwaway signing key, both given through environment variables. All the data is fictional.

A script drove headless Microsoft Edge through the DevTools protocol. It typed into the forms and clicked the buttons, as an admin would. Two steps needed a courier: a parcel is picked up and moves along only through a courier's scans (`Courier` role). For those, the script uploaded scans to the API directly, with a Courier token from the Development-only `/dev/token`.

## Result

```text
PASS dashboard after sign-in | total 0
PASS 400 from the API shown next to the phone field | alert "Some details need correcting.", phone "recipientPhone must have 7 to 15 digits and may contain only a leading +, spaces, hyphens and brackets."
PASS create | /shipments/APX-24100001?created=true | Created
PASS 409 on a duplicate tracking number | This change conflicts with the shipment's current state.A shipment with the tracking number APX-24100001 already exists.Reference: 00-6f34fe385373769a515b6f78941ea44c-67781cdfb2d9b335-03
PASS list shows 3
PASS city filter
PASS open by tracking number | /shipments/APX-24100003
PASS edit | Changes saved.
courier scans: 200 PickedUp / 200 InTransit
PASS scan history | status In transit, rows 2
courier scan meanwhile: 200 PickedUp
PASS 409 on delete after pickup | This change conflicts with the shipment's current state.Only a shipment in Created status can be deleted; this one is PickedUp.Reference: 00-3628fa3efe9d59b8a93fc6b53f66c929-90f24179a220b725-03 | badge now Picked up
PASS delete | /shipments?deleted=APX-24100003
PASS 404 | Not found.No shipment has the tracking number APX-24109999.Reference: 00-f9c9b16cd884e222d81f85bb967d97e9-3f66801e4c3281bd-03
PASS dashboard counts | total 2, picked up 1, in transit 1
ALL PASSED
```

The alert texts run together above because the script reads the alert's text without its line breaks. On the page, the title, the API's explanation and the reference are on separate lines.

## What each step shows

| Step | Brief | What happened |
|---|---|---|
| Create with a bad phone number | B2, B3 | The panel's own checks passed. The API refused the phone number with a 400 ValidationProblemDetails, and the panel showed the API's message under the phone field. With the number corrected, the shipment was created. That the message goes away when the field is edited is checked by the bUnit test `The_apis_validation_errors_appear_next_to_their_fields` |
| Create, twice more | B2 | Each shipment opened on its details page with "Shipment created" |
| Same tracking number again | B3 | The API answered 409, and the panel showed it with the API's reason and the reference to quote |
| List, filter by city, open by number | B2 | The list showed all three shipments, the city filter one. ` apx-24100003 ` (lower case, with spaces) opened APX-24100003 |
| Edit | B2 | The city changed from Portside to Harbourside |
| Courier scans, then the details page | B2 | The scan history listed both scans, oldest first. The status was In transit, and Delete was disabled with the reason |
| Delete after a pickup the page had not seen | B3 | The page still offered Delete. The courier's pickup arrived meanwhile, and the API refused the delete with 409. The panel showed why and reloaded the shipment, whose badge became Picked up |
| Delete | B2 | After confirmation in the dialog, the list said "Shipment APX-24100003 was deleted" |
| Unknown tracking number | B3 | "Shipment not found", with the API's 404 explanation |
| Dashboard | B2 | 2 shipments, 1 picked up and 1 in transit, with each tile linking to the filtered list |

## What was not tested live

**403:** an Admin token is allowed every operation that the panel offers. The panel never offers a status change (Courier only), so an admin meets no 403 in normal use. The panel's handling of a 403 is covered by bUnit tests (`A_refused_save_keeps_the_form_and_says_why`). It also has a unit test of the message.

**401:** the S7 check covered the 401, so it was not repeated here.

## Logs

**Corrected on 2026-12-14, during S9.** This section first said that neither app logged a warning or an error. That was wrong: the search for them used the wrong pattern (the console writes the level inside the brackets, `[15:20:48 WRN]`), so it found nothing. Searched again with the right pattern, the run's logs show:

- **The API:** one warning per refused request ("Request rejected with 404", or with 409), which is how the API records a refusal ([OBSERVABILITY.md](../../../OBSERVABILITY.md)). There is also one warning at start-up, that no partner API keys are configured. Every one of these is expected.
- **The panel:** one error, "Unhandled exception in circuit", with a `TaskCanceledException` inside QuickGrid's own `DisposeAsync`, which calls the browser to release the grid's script. It came 43 seconds after the last browser connection of an earlier, failed attempt had closed, when the script had killed headless Edge. So the framework was disposing a circuit whose browser was already gone, and no page was open to show it. It could not be reproduced in S9, neither by leaving the list within the circuit nor by closing the browser on it. The S9 runs logged no such error ([live-check-s9.md](live-check-s9.md#logs)).

The throwaway password, and anything shaped like a JWT, were searched for in both apps' console output and log files: there were no matches.

## Screenshots

The S8 screenshots in [`../screenshots`](../screenshots) were taken on the same day, the same way: a second script drove headless Edge at 1280×820 against the same API and database, signed in as `live.admin`, and saved each page with the DevTools protocol's `Page.captureScreenshot`. A capture holds only the page, with no browser bar, bookmarks or taskbar. Before the screenshots, the script created three more fictional shipments (APX-24100004 to APX-24100006). After them, both apps were stopped, the database was dropped and the throwaway password was deleted.

`admin-login.png` was retaken then too. It now shows the S7 fix: after a wrong password, coming from a sign-out, the page shows the error only, without the "signed out" notice.
