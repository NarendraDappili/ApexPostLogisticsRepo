# Week 9 evidence: the Branch Operations Toolkit

Screenshots of the .NET MAUI app [`src/ApexPost.Branch`](../../src/ApexPost.Branch), on Android and on Windows, in the light and the dark theme. All were taken against the running API with its SQL Server database, except those from the student's phone.

- **The screenshots in `android` come from the emulator, not from a phone** (Pixel 7, API level 36). Its camera shows a virtual room with a label on the wall, and its location was set by hand to a point in Pune. The times and accuracies on the screens therefore say nothing about a real phone.
- **The data is fictional.** The shipments are those that [`scripts/branch/Add-SampleShipments.ps1`](../../scripts/branch/Add-SampleShipments.ps1) adds to a new database, and the CSV file is [`samples/shipments.csv`](../../samples/shipments.csv). The account `branch.test` was made for the test.

How each use case works is in [WEEK9-DESIGN.md](../../WEEK9-DESIGN.md). How to run the app is in the [README](../../README.md#branch-app-weeks-7-to-9).

## The whole flow, recorded

[recording.mp4](android/recording.mp4), 83 seconds: scan, details, intake with photo and location, back to the details, then a dispatch bag with three scans and its summary.

It is one run on the emulator, driven by a script. The run took 160 seconds because the emulator's camera is slow on this PC. Stretches of waiting were cut out, so the clock on the screen jumps; nothing was added or put in another order.

## Android

### UC1: scan a label

| Screen | Light | Dark |
|---|---|---|
| The scanner preview | [view](android/light/05-scanner-preview.png) | [view](android/dark/05-scanner-preview.png) |
| The label is read, with its number and time | [view](android/light/06-scan-read.png) | [view](android/dark/06-scan-read.png) |
| Result for an existing shipment: its details page | [view](android/light/07-details.png) | [view](android/dark/07-details.png) |
| Result for a number without a shipment: Create shipment | [view](android/light/08-unknown.png) | [view](android/dark/08-unknown.png) |
| The new shipment form, with the scanned number filled in | [view](android/light/09-create.png) | [view](android/dark/09-create.png) |

### UC2: receive at the counter

| Screen | Light | Dark |
|---|---|---|
| The intake page with a photo and the condition | [view](android/light/10-intake-form.png) | [view](android/dark/10-intake-form.png) |
| The end of the form, with the notes | [view](android/light/11-intake-form-end.png) | [view](android/dark/11-intake-form-end.png) |
| The saved intake, with its location | [view](android/light/15-intake-saved.png) | [view](android/dark/15-intake-saved.png) |
| The details page showing the intake | [view](android/light/16-details-intake.png) | [view](android/dark/16-details-intake.png) |

### UC3: dispatch bag

The bag list and the summary show two different runs, so their numbers of rejected scans differ.

| Screen | Light | Dark |
|---|---|---|
| A parcel is added | [view](android/light/18-bag-scanning.png) | [view](android/dark/18-bag-scanning.png) |
| A duplicate is rejected | [view](android/light/19-bag-duplicate.png) | [view](android/dark/19-bag-duplicate.png) |
| A number without a shipment is rejected | [view](android/light/20-bag-unknown.png) | [view](android/dark/20-bag-unknown.png) |
| The bag with three parcels, grouped by city | [view](android/light/21-bag.png) | [view](android/dark/21-bag.png) |
| The summary of a closed bag | [view](android/light/22-bag-summary.png) | [view](android/dark/22-bag-summary.png) |

### UC4: label

| Screen | Light | Dark |
|---|---|---|
| The label with its QR code and barcode | [view](android/light/17-label.png) | [view](android/dark/17-label.png) |

### UC5: CSV import

| Screen | Light | Dark |
|---|---|---|
| The preview, the valid rows | [view](android/light/23-csv-preview.png) | [view](android/dark/23-csv-preview.png) |
| The preview, the rows that are not valid, each with its reason | [view](android/light/24-csv-preview-invalid.png) | [view](android/dark/24-csv-preview-invalid.png) |
| The import in progress | [view](android/light/25-csv-importing.png) | [view](android/dark/25-csv-importing.png) |
| The result, with the API's 409 for a number that already exists | [view](android/light/26-csv-result.png) | [view](android/dark/26-csv-result.png) |
| The result, with a phone number that the API refused | [view](android/light/27-csv-result-errors.png) | [view](android/dark/27-csv-result-errors.png) |

### UC6: branch finder

| Screen | Light | Dark |
|---|---|---|
| The branches sorted by distance | [view](android/light/28-branches.png) | [view](android/dark/28-branches.png) |

### UC7: day report

The file saved in the light run is [day-report-2026-12-28.csv](android/day-report-2026-12-28.csv).

| Screen | Light | Dark |
|---|---|---|
| The report summary | [view](android/light/29-report.png) | [view](android/dark/29-report.png) |
| The file is saved | [view](android/light/31-report-saved.png) | [view](android/dark/31-report-saved.png) |
| The saved file in the Files app | [view](android/light/30-report-file.png) | [view](android/dark/30-report-file.png) |

### Permissions

Without the camera, the tracking number can be entered. Without the location, the intake can be saved without a place.

| Screen | Light | Dark |
|---|---|---|
| Camera: Android asks | [view](android/light/01-camera-question.png) | [view](android/dark/01-camera-question.png) |
| Camera: refused once, the app offers Allow | [view](android/light/02-camera-refused.png) | [view](android/dark/02-camera-refused.png) |
| Camera: refused for good, the app offers Open settings | [view](android/light/03-camera-refused-for-good.png) | [view](android/dark/03-camera-refused-for-good.png) |
| The settings page of Android that Open settings shows | [view](android/light/04-camera-android-settings.png) | [view](android/dark/04-camera-android-settings.png) |
| Location: Android asks | [view](android/light/12-location-question.png) | [view](android/dark/12-location-question.png) |
| Location: refused once, the app offers Allow | [view](android/light/13-location-refused.png) | [view](android/dark/13-location-refused.png) |
| Location: refused for good, the app offers Open settings | [view](android/light/14-location-refused-for-good.png) | [view](android/dark/14-location-refused-for-good.png) |

### Settings

| Theme chosen | Screenshot |
|---|---|
| System, while Android is light | [view](android/light/32-settings.png) |
| System, while Android is dark | [view](android/dark/32-settings.png) |
| Light | [view](android/light/33-settings-light.png) |
| Dark | [view](android/light/34-settings-dark.png) |

## Windows: what replaces each device feature

| Feature | On Windows | Light | Dark |
|---|---|---|---|
| Scanning a label | The page says that the scanner is not available, and the number is entered | [view](windows/light/01-scanner-typed-number.png) | [view](windows/dark/01-scanner-typed-number.png) |
|  | Continue opens the same details page | [view](windows/light/02-details.png) | [view](windows/dark/02-details.png) |
| Scanning a bag | The numbers are entered one after another, with the same checks (here a duplicate) | [view](windows/light/05-bag-typed-duplicate.png) | [view](windows/dark/05-bag-typed-duplicate.png) |
|  | The bag that results | [view](windows/light/06-bag.png) | [view](windows/dark/06-bag.png) |
| Taking a photo | A picture file is chosen instead | [view](windows/light/04-intake-photo-file.png) | [view](windows/dark/04-intake-photo-file.png) |
| Location | Windows can give a location too. Until it does, the branches are in alphabetical order | [view](windows/light/07-branches.png) | [view](windows/dark/07-branches.png) |
| Label | Works as on Android | [view](windows/light/03-label.png) | [view](windows/dark/03-label.png) |
| CSV file | Works as on Android, with the file dialog of Windows | [view](windows/light/08-csv-preview.png) | [view](windows/dark/08-csv-preview.png) |

The branch finder was photographed before Windows had found the location, so that the picture does not show where the PC stands. For the same reason there is no Windows screenshot of a saved location. A refused location was not tried on Windows. Windows PCs do not vibrate, so the messages alone tell whether a scan was accepted.

## On the student's phone

The student took these on their own Android phone on 28 December 2026. The phone could not reach the API, so the app ran with its built-in sample shipments ([README](../../README.md#branch-app-weeks-7-to-9), step 7). Coordinates, a photographed address and people in the background are covered.

| What | Screenshots |
|---|---|
| The own label, shown by the Windows app on a laptop and scanned with the phone | [first scan](phone/d1-screen-1.jpg), [second](phone/d1-screen-2.jpg), [third](phone/d1-screen-3.jpg). The sample data does not contain this number, so the app offers to create it |
| A scan that opened its shipment | [view](phone/scan-opened-shipment.jpg) |
| The label page | [view](phone/label-page.jpg) |
| Camera refused once, and for good | [once](phone/d4-camera-refused.jpg), [for good](phone/d4-camera-refused-for-good.jpg) |
| Location refused once, and for good | [once](phone/d4-location-refused.jpg), [for good](phone/d4-location-refused-for-good.jpg) |
| Photo sizes | [1](phone/d2-photo-1.jpg), [2](phone/d2-photo-2.jpg), [3](phone/d2-photo-3.jpg) |
| Location, Medium | [1](phone/d3-medium-1.jpg), [2](phone/d3-medium-2.jpg), [3](phone/d3-medium-3.jpg) |
| Location, High | [1](phone/d3-high-1.jpg), [2](phone/d3-high-2.jpg), [3](phone/d3-high-3.jpg) |
| Dispatch bag with a limit of 2 | [added](phone/d7-1-added.jpg), [duplicate](phone/d7-2-duplicate.jpg), [full](phone/d7-4-full.jpg), [unknown number, in a second bag](phone/d7-3-unknown.jpg) |
| The handwritten parcel label, photographed with the phone's own camera and not in the app. The year on it should read 2026 | [view](phone/parcel-label-handwritten.jpg) |

## Measurements

The screenshots behind [DECISIONS.md](../../DECISIONS.md) are in [phone](phone) and, for the emulator and Windows, in [decisions](decisions). That file links the numbers to them.

## Not here yet

The assignment also asks for evidence that only the student can make, and this folder does not have it yet: the handwritten parcel label received in the app with a photo and the location, the trainer's personal code and the handwritten summary of the decisions. None of the screenshots above stands for one of them.

The own label was also scanned on the emulator: [own-label-scanned.png](android/own-label-scanned.png) shows a label that the Windows app made and saved as a picture, read by the app on the emulator.
