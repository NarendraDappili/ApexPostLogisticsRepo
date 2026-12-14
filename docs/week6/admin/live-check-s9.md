# S9 live check: each error the admin panel shows, against the running API

This check ran on 2026-12-14 on the developer machine, set up as for [S8](live-check-s8.md):
- The API (`https://localhost:7245`) and the admin panel (`https://localhost:7249`) ran in Development.
- The database was a throwaway, `ApexPostDb_AdminLive`. It was created from the migrations, started empty and was dropped afterwards.
- The admin account `live.admin` had a throwaway password. The API had a throwaway signing key, kept the same across the API restart in the "API down" step so that the panel's session stayed valid.
- The account and the key were given to the API through environment variables, and the files that held them were deleted afterwards.
- All the data is fictional.

A script drove headless Microsoft Edge through the DevTools protocol, as an admin would, and took the screenshots. It worked at 1280×820 with `Page.captureScreenshot`, which captures only the page.

Two steps needed something an admin cannot do:
- **A courier moved a shipment on while its edit form was open.** The script called the courier-only `PATCH …/status` directly, with a Courier token from the Development-only `/dev/token`.
- **The API went down and came back.** The script waited while the API process was stopped, and again while it was started.

## Result

```text
PASS signed in | /
PASS three shipments created
PASS 400 shown under the phone field by its label | Phone must have 7 to 15 digits and may contain only a leading +, spaces, hyphens and brackets.
PASS 400 offers no Try again
PASS 409 on create links to the existing shipment | This change conflicts with the shipment's current state.
     A shipment with the tracking number APX-24200001 already exists.
     Reference: 00-3a18a59e7de931646ff15d1c3307944a-4738a4bff575dfeb-03
     Nothing was created. Choose another tracking number, or open APX-24200001 if it is the shipment you meant.
PASS the link opens it | /shipments/APX-24200001
PASS 404 has its own page | Not found.
     No shipment has the tracking number APX-24299999.
     Reference: 00-998e577c7916ea5fc6870845c2fe098c-812178b145f53615-03
  courier, meanwhile: PickedUp 200, InTransit 200, OutForDelivery 200, Delivered 200
PASS 409 on save offers Reload and keeps the form | This change conflicts with the shipment's current state.
     The shipment is Delivered; its details can no longer change.
     Reference: 00-8b8be665512836dcefa527af4b3e600f-ff473d5c840ca592-03
     Your changes were not saved. Someone else changed the shipment meanwhile, or a courier's scan moved it on. Reload the shipment
PASS Reload shows the shipment is now final, with no form | This shipment is delivered, which is final: its details can no longer change. Back to the shipment
PASS list shows 2 rows and no visible padding rows | visible padding rows 0
  (API stopped)
PASS API down: the dashboard says so with Try again | The ApexPost API cannot be reached.
     Nothing was changed. Check your connection and try again in a moment.
PASS Try again after the API is back shows the counts | total 3, delivered 1
PASS an unknown panel address has its own page | The admin panel has no page at this address. Check the address, or go to the dashboard.
ALL PASSED
```

One change was made after this run. The 404 page had repeated the API's sentence "No shipment has the tracking number …" below the alert that already shows it, so the page's own text now gives only the likely reasons and the way back. The panel was rebuilt, and the 404 step was run again on its own:

```text
PASS signed in | /
PASS 404 has its own page | The shipment may have been deleted, or the tracking number may be mistyped. Back to the list.
```

## What each step shows

| Step | Brief | What happened | Screenshot |
|---|---|---|---|
| Create with the phone number `12` | B3 | The form's own checks passed, and the API refused the number with a 400 ValidationProblemDetails. The panel showed "Some details need correcting." with the reference. Under the phone field it showed the API's message, naming the field by its label: "Phone must have…", where the API wrote `recipientPhone`. No "Try again": the same request would be refused again | [admin-create-validation.png](../screenshots/admin-create-validation.png) |
| Create with ` apx-24200001 `, a number in use | B3 | The API answered 409 with its reason and the reference. The panel added "Nothing was created" and a link to APX-24200001, normalised from what was typed, and the link opened it | [admin-conflict.png](../screenshots/admin-conflict.png) |
| Open APX-24299999, which does not exist | B3 | A page of its own, "Shipment not found", with the API's 404 and the reference, the likely reasons and a link back to the list | [admin-not-found.png](../screenshots/admin-not-found.png) |
| Edit APX-24200002 while a courier delivers it | B3 | The form was open on Portside. Meanwhile the courier moved the shipment to Delivered (four 200s). Saving the city as Lakeview got a 409 with the API's reason, "The shipment is Delivered; its details can no longer change." The panel kept the form as typed and offered "Reload the shipment" | [admin-edit-conflict.png](../screenshots/admin-edit-conflict.png) |
| Reload the shipment | B3 | The page loaded the shipment as it is now. It is delivered, so the page said this is final and showed no form, with a link back to the shipment | [admin-edit-reloaded.png](../screenshots/admin-edit-reloaded.png) |
| The list, filtered to Portside | B2 | Two shipments. QuickGrid's empty padding rows are hidden, and the pager sits under the last row. APX-24200002 is Delivered with "None yet" as its latest scan: its status was moved by `PATCH …/status`, not by scans | [admin-list.png](../screenshots/admin-list.png) |
| The API stopped, then the dashboard opened | B3 | "The ApexPost API cannot be reached. Nothing was changed…", with "Try again". No reference, because no request reached the API | [admin-api-down.png](../screenshots/admin-api-down.png) |
| The API started again, then Try again | B3 | The counts appeared: 3 shipments, 1 delivered. The session had survived the restart, because the token is the API's and the signing key was the same | — |
| An address the panel has no page for | B3 | "Page not found", with a link to the dashboard, in place of the template's "Sorry, the content you are looking for does not exist." | — |

## What was not tested live

**403.** An admin cannot meet a 403 through the panel. The API gives the Admin role every operation the panel offers, and the panel offers nothing that needs another role: status changes and scans are Courier-only, and the panel never calls them. So a real 403 could not be produced for a screenshot without faking one, and none was faked. Instead, bUnit tests render the panel's 403 handling with the API's 403 ProblemDetails:
- the shipment's details and edit pages show "Not allowed", with the API's reason, the reference and a way back, and no form (`A_shipment_the_account_may_not_open_…`);
- a refused save keeps the form and says why (`A_refused_save_keeps_the_form_and_says_why`);
- the alert has its own colour and offers no "Try again" (`Try_again_is_not_offered_for_a_refusal`).

The panel's own 403, for a signed-in account without the Admin role, is the S7 page "Not allowed", tested since S7.

**401.** The S7 check covered the 401 live. The bUnit tests also cover a 401 on the dashboard and on saving the edit form, with the return to the same page.

## Logs

Both apps' console output was searched for `WRN`, `ERR` and `FTL`:

| App | What was logged | Expected? |
|---|---|---|
| The API, first run | 2 × "Request rejected with 404", 1 × 409 `TrackingNumberInUseException`, 1 × 409 `ShipmentFinishedException`, and the start-up warning that no partner API keys are configured | Yes: the API records each refusal as a warning |
| The API, after the restart | 2 × "Request rejected with 404" (the 404 step run again) and the same start-up warning | Yes |
| The panel | 2 × "An API call from the admin panel failed with null, reference null", while the API was down | Yes: the panel logs a failure the admin cannot fix (no answer, or a 5xx), and not a refusal |

There was no error in either app. The [S8 check's log section](live-check-s8.md#logs) has been corrected: its search had used the wrong pattern.

The throwaway password, and anything shaped like a JWT, were searched for in both apps' console output and log files: there were no matches.
