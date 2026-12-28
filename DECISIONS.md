# Week 9 decisions (D1 to D8)

**How this file was made.** The student measured D1, D2, D3, D4 and D7 on their own Android phone and took those screenshots. The student chose the barcode library (D1) and what is passed between pages (D6). Claude Code ran the measurements on the emulator and in the Windows app, proposed the other values and drafted this text, with the trainer's permission to use AI for it, as the student reported.

**Where it was measured.** On 28 December 2026. The phone ran the app with its built-in sample shipments, because it could not reach the API (README, step 7). D5 and D8 come from the Windows app with the running API. Emulator results are named as such. Coordinates, a photographed address and people in the background are covered in the phone screenshots.

## D1: barcode library

**Options:** `ZXing.Net.Maui`, or `BarcodeScanning.Native.Maui` with `QRCoder`.

Time from the first camera picture to the decoded number, for the same label on a laptop screen, scanned with the phone:

| Attempt 1 | Attempt 2 | Attempt 3 | Middle value |
|---|---|---|---|
| [1.89 s](docs/week9/phone/d1-screen-1.jpg) | [0.58 s](docs/week9/phone/d1-screen-2.jpg) | [0.59 s](docs/week9/phone/d1-screen-3.jpg) | 0.59 s |

The frame is red because the phone's sample data does not contain this number. The code itself was read correctly each time, although the screen made a visible pattern in the picture. Paper was not tested, because there was no printer.

On the emulator, the two codes were also tried separately, three times each. The middle value was 1.33 s for the QR code and 0.72 s for the barcode, with one barcode scan of [11.14 s](docs/week9/decisions/d1-bar-1.png).

**Choice:** ZXing. One package both reads the codes and makes the label, where the other option needs two. The second library was not tried, so there is no comparison of their speed.

**Trade-off:** ZXing has no camera scanner on Windows, and one barcode scan on the emulator took 11 seconds. The label carries both codes, so the scanner can use whichever it reads first.

**With more time:** measure both libraries on the phone, with a printed label and in poor light.

## D2: photo quality and size

**Options:** keep the camera's file, or make a smaller JPEG.

| Photo with the phone | From the camera | Kept | Kept share |
|---|---|---|---|
| [Photo 1](docs/week9/phone/d2-photo-1.jpg) | 1.7 MB | 89 KB | 5% |
| [Photo 2](docs/week9/phone/d2-photo-2.jpg) | 1.7 MB | 89 KB | 5% |
| [Photo 3](docs/week9/phone/d2-photo-3.jpg) | 1.6 MB | 77 KB | 5% |

All three show the same envelope. The kept photo is about a twentieth of the original, so 1000 photos would take less than 100 MB on the phone. On the emulator the saving was only about half ([example](docs/week9/decisions/d2-label.png)), because its camera takes 960 × 1280 pixels, below the app's limit.

**Choice:** the longest side at most 1600 pixels, JPEG quality 80. The number on the label stays easy to read. Photos are stored in the app's own folder. On Android other apps cannot read it; on Windows, programs run by the same user can. A photo is deleted after 30 days, the next time an intake is saved; the record itself stays.

**Trade-off:** the original is gone, so nobody can zoom in further on small damage. After 30 days a complaint can only use the written condition and notes.

**With more time:** photograph real damage at several sizes, and find the smallest that still shows it.

## D3: location accuracy and speed

**Options:** Medium or High accuracy; use the last known position or always ask for a new one.

With the phone, all in the same place within a few minutes:

| Setting | Attempt 1 | Attempt 2 | Attempt 3 | Average time |
|---|---|---|---|---|
| Medium | [1.2 s, 20 m](docs/week9/phone/d3-medium-1.jpg) | [1.2 s, 20 m](docs/week9/phone/d3-medium-2.jpg) | [5.1 s, 20 m](docs/week9/phone/d3-medium-3.jpg) | 2.5 s |
| High | [1.2 s, 13 m](docs/week9/phone/d3-high-1.jpg) | [7.9 s, 13 m](docs/week9/phone/d3-high-2.jpg) | [0.1 s, 38 m](docs/week9/phone/d3-high-3.jpg) | 3.1 s |

High was more exact twice and less exact once. Its last answer came after 0.1 seconds, probably a position that the phone had just found. A later intake with High also took 0.1 seconds and was accurate to only 100 m. Indoors and outdoors were not compared.

**Choice:** High, with a timeout of 15 seconds. The slowest attempt took 7.9 seconds, so 15 leaves room for a worse place. The app does not ask for the last known position, because it can be hours old and the intake must show where the parcel is now. Android may still answer with a very recent one, as the 0.1 seconds suggest. Settings offers Medium.

**Trade-off:** High can use more battery, and indoors a clerk may wait the full 15 seconds. The intake can then be saved without a place.

**With more time:** measure indoors and outdoors, and try again when a position is less exact than, say, 50 m.

## D4: when to ask for permissions

**Options:** ask for everything when the app starts, or ask when a feature needs it.

| Moment | Camera | Location |
|---|---|---|
| Android asks | [when the scanner opens](docs/week9/android/light/01-camera-question.png), or when a photo is taken | [on "Mark received here"](docs/week9/android/light/12-location-question.png), or when the branch finder opens |
| Refused once | [message and Allow](docs/week9/phone/d4-camera-refused.jpg) | [message and Allow](docs/week9/phone/d4-location-refused.jpg) |
| Refused for good | [message and Open settings](docs/week9/phone/d4-camera-refused-for-good.jpg) | [message and Open settings](docs/week9/phone/d4-location-refused-for-good.jpg) |
| Work goes on by | typing the number, or saving without a photo | saving without a place, or choosing a branch from the list |

The refusals were tried on the phone, the camera in the scanner and the location in the branch finder. The two pictures of Android's question come from the emulator.

**Choice:** ask at the moment of use. The user can then see why the app wants it, and a clerk who never scans is never asked.

**Trade-off:** the question interrupts the first scan, perhaps with a customer waiting.

**With more time:** add a short first-day page where a clerk can allow both before the counter opens.

## D5: errors in a CSV import

**Options:** go on after a refused row, or stop at the first one.

[samples/shipments.csv](samples/shipments.csv) has 15 rows. The second run used a copy with new tracking numbers, so that the first run's rows did not count as duplicates. Both ran in the Windows app.

| Setting | Created | Refused by the API | Not sent, not valid | Left over |
|---|---|---|---|---|
| [Go on](docs/week9/decisions/d5-continue.png) | 7 | 2 | 6 | 0 |
| [Stop](docs/week9/decisions/d5-stop.png) | 2 | 1 | 6 | 6 |

- **Rows that are not valid** are found before anything is sent, and each shows its reason.
- **A number that is in the file twice:** the first row counts, and the second is marked not valid.
- **A 409 from the API** marks the row Refused, with the API's sentence. The existing shipment is not changed.

**Choice:** go on. One existing number on line 4 would otherwise have held back 6 rows, 5 of which were good. A switch on the page allows stopping. A lost connection or an ended session always stops the import. A file may have up to 200 rows, because each row is a separate call and someone waits for it.

**Trade-off:** a file that is wrong as a whole, such as last week's, is tried to the end. Cancel stops it between two rows.

**With more time:** save the refused rows as a new CSV file, ready to correct and import again.

## D6: pass the object or an ID

**Options:** always pass an ID and read from the API, or pass the object that is already loaded.

| Passed | To | What was seen |
|---|---|---|
| Tracking number | details, label, intake, new shipment | The page reads the shipment again, so it opens the same way from the list or the scanner and is up to date |
| `DispatchBag` object | bag summary | The API has no bag to read, so an ID would lead nowhere |
| `Shipment` object | edit page | The details page has just read it, so no second call is needed |

**Choice:** an ID wherever the API can answer, and an object where it cannot or has just done so. Objects travel in `ShellNavigationQueryParameters`, which delivers them once, so an old object cannot come back later. The code is in [WEEK9-DESIGN.md](WEEK9-DESIGN.md#2-passing-a-complex-object).

**Trade-off:** opening details always costs a call. The edit page can show data that someone else changed a moment ago.

**With more time:** have the API send a version with each shipment, so that the edit page can warn about such a change.

## D7: rules for a dispatch bag

**Options:** a hard limit or only a warning; reject unknown numbers or accept them with a mark.

Tried on the phone with the limit set to 2. The unknown number was scanned in a second bag:

| Scan | Result | Count |
|---|---|---|
| APX-24000001 | [added](docs/week9/phone/d7-1-added.jpg) | 1 of 2 |
| APX-24000001 again | [rejected: "is already in the bag"](docs/week9/phone/d7-2-duplicate.jpg) | 1 of 2 |
| APX-99000123, no such shipment | [rejected: "There is no shipment"](docs/week9/phone/d7-3-unknown.jpg) | 1 of 2 |
| APX-24000002 | [added, "The bag is full"](docs/week9/phone/d7-4-full.jpg) | 2 of 2 |
| A third parcel, on the emulator | not read: the scanner has stopped, and no call reached the API | 2 of 2 |

**Choice:** a limit of 20, which Settings can change. At the limit the scanner stops and says what to do. A duplicate or an unknown number is rejected with a red frame, a message and a long vibration, and the summary counts both.

**Trade-off:** 20 is an estimate, not based on real bags. A parcel with an unknown number has to be handled apart, even when the mistake is in the system.

**With more time:** ask branch staff how many parcels a bag holds, and also limit its weight.

## D8: the four device features on Windows

**Options:** hide a feature that Windows lacks, show an error, or offer another way.

| Feature | What the Windows app does | Why |
|---|---|---|
| Scanner | [says it is not available, and takes a typed number](docs/week9/windows/light/01-scanner-typed-number.png) | The library has no camera scanner for Windows |
| Photo | [takes a picture file instead](docs/week9/windows/light/04-intake-photo-file.png) | A desktop rarely has a camera facing the parcel |
| Location | uses the Windows location service; until it answers, [the branches are in alphabetical order](docs/week9/windows/light/07-branches.png) | Windows offers it, though less exactly than GPS |
| Vibration | nothing; [the message and icon](docs/week9/windows/light/05-bag-typed-duplicate.png) tell the result | PCs do not vibrate |

**Choice:** offer another way, so that every use case can be finished on Windows.

**Trade-off:** typing is slower than scanning, and mistakes are easier. The app checks the form of the number while it is typed. Refusing the location on Windows was not tested.

**With more time:** support a USB barcode scanner, which types the number like a keyboard.
