# Week 9 Design Decisions (D1 to D8)

This document explains the decisions I made for the Week 9 project. For each topic, I looked at the available options, considered the results and limitations, and selected the approach that I felt was most suitable for the application. I have included the test observations and screenshots that support these decisions.

**Test setup:** The tests were done on 28 December 2026. On my phone, the app was using its built-in sample shipments because it could not connect to the API (README, step 7). The D5 and D8 tests were done in the Windows app while the API was running. Emulator results are identified separately. I have covered coordinates, a photographed address and people in the background in the phone screenshots.

## D1: Barcode library

**Options considered:** ZXing.Net.Maui and BarcodeScanning.Native.Maui with QRCoder.

I scanned the same label shown on a laptop screen using my phone. I measured the time from the first camera frame to the decoded number.

| Attempt 1 | Attempt 2 | Attempt 3 | Middle value |
|---|---|---|---|
| [1.89 s](docs/week9/phone/d1-screen-1.jpg) | [0.58 s](docs/week9/phone/d1-screen-2.jpg) | [0.59 s](docs/week9/phone/d1-screen-3.jpg) | 0.59 s |

The scanner showed a red frame because this number was not present in the sample data on my phone. Even so, it read the code correctly in all three attempts. There was a visible pattern on the screen in the camera image. I could not test a printed label because I did not have a printer.

The QR code and barcode were also tested separately on the emulator, three times each. The middle time was 1.33 seconds for the QR code and 0.72 seconds for the barcode. One barcode attempt took [11.14 seconds](docs/week9/decisions/d1-bar-1.png).

**Decision:** I chose ZXing. It can read the codes and generate the label, so I only need one package. The other option needs two packages. I did not test the second library, so I cannot say which one is faster.

**Downside:** ZXing does not provide a camera scanner for Windows. Also, one barcode scan on the emulator took 11 seconds. Since the label contains both a QR code and a barcode, the scanner can use whichever one it reads first.

**If I had more time:** I would test both libraries on the phone using a printed label and try scanning in poor lighting.

## D2: Photo quality and size

**Options considered:** Keep the original camera image, or resize it and save it as a smaller JPEG.

| Photo taken with phone | Original size | Saved size | Approx. size kept |
|---|---|---|---|
| [Photo 1](docs/week9/phone/d2-photo-1.jpg) | 1.7 MB | 89 KB | 5% |
| [Photo 2](docs/week9/phone/d2-photo-2.jpg) | 1.7 MB | 89 KB | 5% |
| [Photo 3](docs/week9/phone/d2-photo-3.jpg) | 1.6 MB | 77 KB | 5% |

All three photos show the same envelope. The saved image is around one-twentieth of the original size. Based on these results, 1,000 photos would use less than 100 MB. On the emulator, the reduction was only around half ([example](docs/week9/decisions/d2-label.png)). Its camera image is 960 × 1280 pixels, which is already smaller than the app's limit.

**Decision:** I kept the longest side at a maximum of 1600 pixels and used JPEG quality 80. The number on the label was still clear enough to read. Photos are saved in the app's own folder. On Android, other apps cannot access that folder. On Windows, programs running under the same user can access it. When a new intake is saved, the app deletes photos that are more than 30 days old. The intake record itself is not deleted.

**Downside:** Once the original image is removed, it is not possible to zoom in further to check small damage. After 30 days, a complaint would have to rely on the written condition and notes.

**If I had more time:** I would take photos of actual damaged parcels at different sizes and check the smallest size that still shows the damage clearly.

## D3: Location accuracy and speed

**Options considered:** Medium or High accuracy, and whether to use the last known location or request a new one.

Both settings were checked on the phone in the same place, within a few minutes of each other.

| Setting | Attempt 1 | Attempt 2 | Attempt 3 | Average time |
|---|---|---|---|---|
| Medium | [1.2 s, 20 m](docs/week9/phone/d3-medium-1.jpg) | [1.2 s, 20 m](docs/week9/phone/d3-medium-2.jpg) | [5.1 s, 20 m](docs/week9/phone/d3-medium-3.jpg) | 2.5 s |
| High | [1.2 s, 13 m](docs/week9/phone/d3-high-1.jpg) | [7.9 s, 13 m](docs/week9/phone/d3-high-2.jpg) | [0.1 s, 38 m](docs/week9/phone/d3-high-3.jpg) | 3.1 s |

High accuracy gave a more accurate result in two attempts, but not in the third. The third result came back in only 0.1 seconds, so it may have been a location the phone had already obtained. In another intake test using High, the result also came back in 0.1 seconds, but the accuracy was only 100 metres. I did not compare indoor and outdoor results.

**Decision:** I chose High accuracy with a 15-second timeout. The slowest test took 7.9 seconds, so 15 seconds gives some extra time in case the location takes longer to arrive. The app does not deliberately request the last known location because it could be hours old, and the intake should record where the parcel is now. Android may still return a very recent location, which could explain the 0.1-second results. The Settings page also allows the user to choose Medium.

**Downside:** High accuracy can use more battery. A staff member working indoors may also have to wait for the full 15 seconds. If a location is not available, the intake can still be saved without one.

**If I had more time:** I would repeat the tests indoors and outdoors, and test again when the reported accuracy is worse than 50 metres.

## D4: When to ask for permissions

**Options considered:** Ask for all permissions as soon as the app starts, or ask only when the user opens a feature that needs them.

| Situation | Camera | Location |
|---|---|---|
| When Android asks | [When the scanner opens](docs/week9/android/light/01-camera-question.png), or when a photo is taken | [When the user selects "Mark received here"](docs/week9/android/light/12-location-question.png), or when the branch finder opens |
| Permission refused once | [Message and Allow option](docs/week9/phone/d4-camera-refused.jpg) | [Message and Allow option](docs/week9/phone/d4-location-refused.jpg) |
| Permission refused permanently | [Message and Open settings option](docs/week9/phone/d4-camera-refused-for-good.jpg) | [Message and Open settings option](docs/week9/phone/d4-location-refused-for-good.jpg) |
| How the user can continue | Type the number or save without a photo | Save without a location or choose a branch from the list |

The permission refusal cases were checked on the phone. The camera permission was checked through the scanner, and the location permission through the branch finder. The screenshots showing Android's permission prompts were taken on the emulator.

**Decision:** I chose to ask for permission only when the related feature is used. At that point, the user can understand why the app needs the permission. For example, a staff member who never uses the scanner will not be asked for camera permission.

**Downside:** The permission prompt can interrupt the first scan, possibly when a customer is waiting.

**If I had more time:** I would add a short first-day setup page so staff can allow the required permissions before the counter opens.

## D5: Errors during CSV import

**Options considered:** Continue importing after a row is rejected, or stop the import at the first rejected row.

The tests used [shipments.csv](samples/shipments.csv), which contains 15 rows. For the second test, a copy with new tracking numbers was used so that rows from the first test would not be treated as duplicates. Both tests were run in the Windows app.

| Setting | Created | Refused by API | Not sent / invalid | Left over |
|---|---|---|---|---|
| [Continue](docs/week9/decisions/d5-continue.png) | 7 | 2 | 6 | 0 |
| [Stop](docs/week9/decisions/d5-stop.png) | 2 | 1 | 6 | 6 |

A few things I noticed during the tests:

- Invalid rows are identified before the app sends anything to the API. The app shows the reason for each invalid row.
- If the same tracking number appears twice in the file, the first row is processed and the second one is marked invalid.
- If the API returns a 409 response, the row is marked as Refused and the API message is shown. The existing shipment is not changed.

**Decision:** I chose to continue after a rejected row. In the test, an existing tracking number on line 4 would have stopped six remaining rows, including five that were valid. The page also has a setting to stop the import instead. If the connection is lost or the session ends, the import stops. I set the file limit to 200 rows because every row requires a separate API call and the user has to wait for the results.

**Downside:** If the whole file is incorrect, for example if the user selects last week's file, the app will still try to process all the rows. The user can cancel the import, and it will stop between rows.

**If I had more time:** I would add an option to save the refused rows into a new CSV file so they can be corrected and imported again.

## D6: Passing an object or an ID between pages

**Options considered:** Always pass an ID and load the data again from the API, or pass an object that is already available in the app.

| What is passed | Destination | Reason |
|---|---|---|
| Tracking number | Details, label and intake pages | The destination page reads the shipment again. It works whether the user opens it from the list or the scanner, and the latest data is loaded. |
| `DispatchBag` object | Bag summary | There is no bag endpoint in the API, so passing an ID would not help. |
| `Shipment` object | Edit page | The details page has already loaded the shipment, so another API call is not needed. |

**Decision:** I pass an ID when the API can load the required data. I pass an object when the API cannot provide it, or when the object has just been loaded and another request is unnecessary. Objects are passed using `ShellNavigationQueryParameters`, which delivers them once. This helps avoid an old object being reused later. The implementation is explained in [WEEK9-DESIGN.md](WEEK9-DESIGN.md#2-passing-a-complex-object).

**Downside:** Opening the details page always makes another API call. On the other hand, the edit page could show data that another user has changed just before the edit starts.

**If I had more time:** I would add a version value to the API response for each shipment. The edit page could then warn the user if the shipment has changed since it was loaded.

## D7: Rules for a dispatch bag

**Options considered:** Set a strict maximum number of parcels or only show a warning; reject unknown tracking numbers or allow them with a warning.

This was checked on the phone with the bag limit temporarily set to 2. An unknown tracking number was also scanned into a second bag.

| Scan | Result | Count |
|---|---|---|
| APX-24000001 | [Added](docs/week9/phone/d7-1-added.jpg) | 1 of 2 |
| APX-24000001 again | [Rejected: "is already in the bag"](docs/week9/phone/d7-2-duplicate.jpg) | 1 of 2 |
| APX-99000123, which is not a shipment | [Rejected: "There is no shipment"](docs/week9/phone/d7-3-unknown.jpg) | 1 of 2 |
| APX-24000002 | [Added, with "The bag is full" message](docs/week9/phone/d7-4-full.jpg) | 2 of 2 |
| A third parcel, on the emulator | Not scanned. The scanner had stopped, and no request reached the API. | 2 of 2 |

**Decision:** I set the normal limit to 20, and the user can change it in Settings. When the bag reaches the limit, the scanner stops and shows what happened. If a duplicate or unknown tracking number is scanned, the app rejects it and shows a red frame, a message and a longer vibration. The summary also shows the rejected scans.

**Downside:** The limit of 20 is only an estimate; it has not been based on measurements of real bags. If a parcel has an unknown tracking number, staff have to handle it separately, even if the problem is actually a mistake in the system.

**If I had more time:** I would ask branch staff how many parcels normally fit in a bag and consider adding a weight limit as well.

## D8: The four device features on Windows

**Options considered:** Hide a feature that Windows does not support, show an error, or give the user another way to complete the task.

| Feature | What the Windows app does | Reason |
|---|---|---|
| Scanner | [Shows that scanning is unavailable and lets the user type the number](docs/week9/windows/light/01-scanner-typed-number.png) | The library does not provide a camera scanner for Windows. |
| Photo | [Lets the user choose a picture file instead](docs/week9/windows/light/04-intake-photo-file.png) | A desktop computer usually does not have a camera pointing at the parcel. |
| Location | Uses the Windows location service. Until a location is returned, [branches are shown in alphabetical order](docs/week9/windows/light/07-branches.png). | Windows has a location service, but it may be less accurate than GPS. |
| Vibration | No vibration. The [message and icon](docs/week9/windows/light/05-bag-typed-duplicate.png) show the result instead. | A PC does not normally have a vibration feature. |

**Decision:** I chose to provide another way to complete each task on Windows instead of hiding the feature or showing only an error.

**Downside:** Typing a tracking number is slower than scanning it, and there is more chance of a typing mistake. The app checks the format of the number while the user types. I did not test what happens if the user refuses location permission on Windows.

**If I had more time:** I would add support for a USB barcode scanner. It could work like a keyboard and type the scanned tracking number into the app.
