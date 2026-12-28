# Week 9: Branch Operations Toolkit, design

Week 9 turns the ApexPost Branch App, [`src/ApexPost.Branch`](src/ApexPost.Branch), into the daily tool of a post-office branch: scan a parcel, receive it with a photo and a place, fill a dispatch bag, make a label, import a customer's CSV file, find the nearest branch and export the day's report. The same app runs on Android and Windows and works against the unchanged ApexPost API.

This document covers what the Week 9 assignment asks to be described. [MAUI-DESIGN.md](MAUI-DESIGN.md) describes the whole app, with the rules of each feature in more detail. How to run it is in the [README](README.md#branch-app-weeks-7-to-9), and the screenshots are in [docs/week9](docs/week9/README.md). The design decisions D1 to D8 and the measurements behind them belong in `DECISIONS.md`, which the student writes; this document says only how the app behaves.

**Contents:**
1. [Route table](#1-route-table)
2. [Passing a complex object](#2-passing-a-complex-object)
3. [The move to the Community Toolkit](#3-the-move-to-the-community-toolkit)
4. [Converters and behaviors](#4-converters-and-behaviors)
5. [The use cases: permissions and Windows](#5-the-use-cases-permissions-and-windows)
6. [The theme system](#6-the-theme-system)
7. [What the API does not support](#7-what-the-api-does-not-support)

## 1. Route table

[`Routes.cs`](src/ApexPost.Branch/Navigation/Routes.cs) holds every route name and registers the ten detail pages with `Routing.RegisterRoute`. The names of the parameters are in [`RouteParameters.cs`](src/ApexPost.Branch/Navigation/RouteParameters.cs). ViewModels receive them through `IQueryAttributable`.

**Registered routes**, which open on top of another page:

| Route | Page | Parameters | Who navigates there |
|---|---|---|---|
| `shipment-details` | `ShipmentDetailsPage` | `trackingNumber` (text) | the shipments list; the scanner, in its own place; the new shipment form, after creating |
| `shipment-edit` | `EditShipmentPage` | `shipment` (a `Shipment` object) | the details page |
| `scanner` | `ScannerPage` | `purpose` (`find`, `intake` or `bag`) | Scan in the bottom bar (`find`); the intake page (`intake`); the dispatch bag (`bag`) |
| `intake` | `IntakePage` | `trackingNumber` (text, optional); `scannedValue`, returned by the scanner | the details page, with the number; the dashboard, without it |
| `dispatch-bag` | `DispatchBagPage` | `scannedValue` (a list of numbers), returned by the scanner | the dashboard; "New bag" on the bag summary |
| `bag-summary` | `BagSummaryPage` | `bag` (a `DispatchBag` object) | the dispatch bag, when it is closed |
| `label` | `LabelPage` | `trackingNumber` (text) | the details page |
| `csv-import` | `CsvImportPage` | none | the dashboard |
| `branch-finder` | `BranchFinderPage` | none | the dashboard |
| `day-report` | `DayReportPage` | none | the dashboard |

**Flyout routes**, which switch to a main page from anywhere:

| Route | Page | Parameters | Who navigates there |
|---|---|---|---|
| `//dashboard` | `DashboardPage` | none | the flyout and the bottom bar |
| `//shipments` | `ShipmentsPage` | `status` (a status name or `all`, optional) | the flyout, the bottom bar, the dashboard's cards, the import page, the new shipment form |
| `//newshipment` | `CreateShipmentPage` | `trackingNumber` (text, optional) | the flyout, the dashboard, the shipments list; the scanner, for a number the API does not know |
| `//settings` | `SettingsPage` | none | the flyout, the bottom bar, the dashboard |

**The forms of a URI in the app:**

| Form | Example | Meaning |
|---|---|---|
| relative | `shipment-details?trackingNumber=APX-12345678` | opens on top of the current page |
| absolute | `//shipments?status=Failed` | switches to a main page |
| back | `..` | one page back; `../..` after a delete, to skip the details of a shipment that is gone |
| replace | `../shipment-details?trackingNumber=…`, `../bag-summary` | opens in place of the current page, so Back does not return to the scanner or to a closed bag |

The sign-in page is not a route. It stands in the window in place of the Shell, so Back can never lead into the app after signing out.

## 2. Passing a complex object

Three kinds of value travel between ViewModels. No ViewModel knows a page or another ViewModel: each uses [`INavigationService`](src/ApexPost.Branch/Navigation/INavigationService.cs), a small layer over `Shell.Current.GoToAsync`.

| What | How | Where |
|---|---|---|
| **An ID** in the URI | `GoToAsync("shipment-details?trackingNumber=…")` | details, label, intake, new shipment. The page reads the shipment from the API, so it opens in the same way from the list, the scanner or a form, and is up to date |
| **An object** | `ShellNavigationQueryParameters` | `DispatchBag` to the bag summary, because the API has no copy of a bag to read; `Shipment` to the edit form, which the details page read a moment before |
| **A result** for the page before | `GoToAsync("..", parameters)` | the scanner returns one number to the intake page, and the list of added numbers to the dispatch bag |

**The dispatch bag** is the full example. [`DispatchBag`](src/ApexPost.Branch/Models/DispatchBag.cs) holds its items, the times of the first scan and of closing, the counts of duplicates and unknown numbers rejected, and the total weight. `DispatchBagViewModel` closes the bag and sends the object:

```csharp
await Navigation.GoToAsync(Routes.Replace(Routes.BagSummary), RouteParameters.Bag, bags.Close());
```

The navigation service wraps it:

```csharp
public Task GoToAsync(string uri, string parameter, object value) =>
    Shell.Current.GoToAsync(uri, new ShellNavigationQueryParameters { [parameter] = value });
```

`BagSummaryViewModel` receives it in `ApplyQueryAttributes` and shows it without any call to the API.

**Why `ShellNavigationQueryParameters` and not a dictionary.** Shell keeps a plain dictionary and applies it again when the user comes back to the page. These parameters are delivered once and then forgotten, so an old object cannot overwrite what the user has changed since. The text parameters of a URI are applied again; the shipments list therefore clears its `status` after reading it.

**Leaving safely.** `LeaveAsync` and `ReturnAsync` first check that the page they are called for is still on top. If the user has opened another page from the menu while a save was running, nothing happens.

## 3. The move to the Community Toolkit

`CommunityToolkit.Mvvm` replaces the app's own `ObservableObject`, `RelayCommand` and `AsyncRelayCommand`, and the MAUI Toolkit's `EventToCommandBehavior` replaces its `AppearingBehavior`. The four files were deleted in commit `dc6e6d9` and remain in the Git history.

**Before:** `SignInViewModel` of Weeks 7 and 8, shortened to the user name and the command.

```csharp
public sealed class SignInViewModel : ViewModelBase
{
    private readonly Action _signedIn;
    private string _userName = string.Empty;

    public SignInViewModel(IShipmentDataService data, Action signedIn, string? notice = null)
        : base(data)
    {
        _signedIn = signedIn;
        _notice = notice;
        SignInCommand = CreateCommand(SignInAsync, () => !string.IsNullOrWhiteSpace(UserName) && Password.Length > 0);
    }

    public AsyncRelayCommand SignInCommand { get; }

    public string UserName
    {
        get => _userName;
        set
        {
            if (SetProperty(ref _userName, value ?? string.Empty)) RefreshCommands();
        }
    }

    private async Task SignInAsync()
    {
        Notice = null;
        await Data.SignInAsync(UserName.Trim(), Password);
        Password = string.Empty;
        _signedIn();
    }
}
```

**After:** the same parts of the current [`SignInViewModel`](src/ApexPost.Branch/ViewModels/SignInViewModel.cs).

```csharp
public sealed partial class SignInViewModel(IShipmentDataService data, INavigationService navigation) : ViewModelBase(data, navigation)
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial string UserName { get; set; } = string.Empty;

    private bool CanSignIn => IsIdle && !string.IsNullOrWhiteSpace(UserName) && !string.IsNullOrEmpty(Password);

    [RelayCommand(CanExecute = nameof(CanSignIn))]
    private Task SignInAsync() => RunAsync(CheckAsync);

    private async Task CheckAsync()
    {
        Notice = null;
        await Data.SignInAsync(UserName.Trim(), Password);
        Password = string.Empty;
        Navigation.ShowApp();
    }
}
```

| Before | After |
|---|---|
| a field, a getter and a setter for each property | `[ObservableProperty]` on a partial property; the generator writes the rest |
| `RefreshCommands()` in the setter refreshed every command | `[NotifyCanExecuteChangedFor]` names the command that depends on the property |
| a command property, created in the constructor | `[RelayCommand]` on the method, with the rule in a named `CanSignIn` |
| `App` created the page and passed a callback for "signed in" | the service container creates both, and the ViewModel calls `INavigationService` |

**Elsewhere in the app:**
- `[NotifyPropertyChangedFor]` updates computed properties: a new `City` also updates `Branch` in the shipment form.
- `AllowConcurrentExecutions = false` stands on Save and on the CSV import, so a double tap cannot create a shipment twice.
- `IncludeCancelCommand = true` on the import gives the Cancel button its command. The method receives a `CancellationToken` and stops between two rows.
- `EventToCommandBehavior` runs the load command when a page appears, and the open command when a row of the shipments list is selected.
- `FileSaver` saves the label and the day report.

**Compiled bindings.** Every page, view and `DataTemplate` declares `x:DataType`. The project treats `XC0022`, `XC0024`, `XC0025` and `XC0045` as errors, so a binding that is not compiled, or that names a property that does not exist, fails the build.

## 4. Converters and behaviors

**The app's own converters**, in [`Converters`](src/ApexPost.Branch/Converters):

| Converter | From → to | Where |
|---|---|---|
| `PhotoToImageConverter` | the name of a photo file → its picture, or a placeholder | the intake form and the details page |
| `PositionToTextConverter` | a position → `18.5204° N, 73.8567° E` | the intake card on the details page, the branch finder, the day report |
| `DistanceToTextConverter` | metres → `850 m`, `2.4 km` or `1,175 km` | the branch finder |
| `ImportStateToColorConverter` | the state of a CSV row → its colour | the CSV import |
| `BagCountToColorConverter` | the count and the limit of a bag → blue, amber from 80 %, red when full | the scanner in bag mode, the dispatch bag |
| `StatusToColorConverter`, `StatusToTextConverter` | a shipment status → its colour, its name in words | badges, the status picker and filter |
| `ScanTypeToStatusConverter` | a scan type → the status it leads to | the scan history |
| `IconToGlyphConverter` | a menu item's icon → its character in the icon font | the flyout |

**From the MAUI Toolkit:** `IsStringNotNullOrWhiteSpaceConverter` (a message shows only when there is one), `InvertedBoolConverter` (content that hides while something else shows) and `IsNotNullConverter` (the accuracy, which not every device reports).

**`StringFormat`** formats weights (`{0:F2} kg`), local dates and times (`{0:dd MMM yyyy, HH:mm}`), the accuracy of a position (`Accurate to {0:F0} m`) and distances (`{0} in a straight line`).

**Behaviors:**

| Behavior | On | What it does |
|---|---|---|
| [`TrackingNumberBehavior`](src/ApexPost.Branch/Behaviors/TrackingNumberBehavior.cs) | the tracking number in the scanner and the new shipment form | upper case, only `APX-` and eight digits; typing just the digits adds the prefix. Marks an unfinished number |
| [`NumericRangeBehavior`](src/ApexPost.Branch/Behaviors/NumericRangeBehavior.cs) | the weight (0.1 to 70 kg), the bag limit in Settings (whole numbers from 1 to 100) | marks a text that is no number or is out of range |
| the Toolkit's `EventToCommandBehavior` | pages and the shipments list | turns an event into a command, so the pages need no code-behind for it |

The first two share a base class, [`EntryRuleBehavior`](src/ApexPost.Branch/Behaviors/EntryRuleBehavior.cs), whose `IsValid` the surrounding `FormField` binds to for its red border and hint.

## 5. The use cases: permissions and Windows

### How a permission is asked for

[`DeviceAccess`](src/ApexPost.Branch/Services/DeviceAccess.cs) asks with `Permissions.RequestAsync` at the moment the feature is used, never when the app starts. Each answer has its own message:

```mermaid
flowchart TD
    Use["The user opens or taps the feature"] --> Can{"Does the device<br/>have it?"}
    Can -- no --> Not["Not available: message and<br/>another way to go on"]
    Can -- yes --> Ask["Permissions.RequestAsync"]
    Ask -- granted --> Go["The feature runs"]
    Ask -- refused --> Denied["Message with what it is for,<br/>and the button Allow"]
    Ask -- refused for good --> Forever["Message and the button<br/>Open settings"]
    Denied -- Allow --> Ask
    Forever -- "back from the settings" --> Check["Check again"]
    Check -- granted --> Go
    Check -- still refused --> Forever
```

"Refused for good" means that Android no longer shows its question. The app recognises it when the permission is missing and `ShouldShowRationale` is false. A location that the user allows only approximately counts as granted, and the app shows how accurate it is. The user can always go on without the permission: type the number, leave out the photo or the place, or read the branches in alphabetical order.

| Permission | Asked for | Declared in |
|---|---|---|
| Camera | when the scanner opens, and when the user takes a photo | [`AndroidManifest.xml`](src/ApexPost.Branch/Platforms/Android/AndroidManifest.xml) (`CAMERA`); Windows capability `webcam` |
| Location, while the app is in use | when the user taps "Mark received here", and when the branch finder opens | `ACCESS_COARSE_LOCATION`, `ACCESS_FINE_LOCATION`; Windows capability `location` |
| Vibration | not asked for; Android grants it on installation | `VIBRATE` |
| Files | not asked for on Android 13 and later: the user chooses the file or the place in the system's own dialog | `READ_` and `WRITE_EXTERNAL_STORAGE`, only up to Android 12 |

### Each use case

| Use case | On Android | Permission | On Windows |
|---|---|---|---|
| **UC1 Find by scanning** (`scanner?purpose=find`) | The camera reads the QR code or barcode, and the details open. For a number the API does not know, the page offers "Create shipment" with the number filled in. Any other code is shown as it is | Camera, when the scanner opens | "The camera scanner is not available on this device. Enter the number below." Typing a number does the same as scanning it. The barcode library has no camera support for Windows |
| **UC2 Receive a parcel** (`intake`) | Scan the number or type it in the scanner, take a photo, choose the condition, write notes, then "Mark received here" reads the position and saves. The details page shows the intake | Camera, when a photo is taken. Location, on "Mark received here". Both can be left out | The number is typed in the scanner page, and the photo is chosen as a picture file. The position comes from the Windows location service; without one, the intake can be saved without a place |
| **UC3 Dispatch bag** (`dispatch-bag`, `scanner?purpose=bag`) | The scanner stays open and counts, such as `3 of 20`. A duplicate or unknown number is rejected with a red frame and a vibration. Closing the bag opens its summary | Camera, when the scanner opens | The same bag, filled by typing the numbers. The frame's colour is the only signal, as a PC does not vibrate |
| **UC4 Label** (`label`) | The tracking number as a QR code and a Code 128 barcode, with the city and the weight. It can be saved as a picture | None to show it. To save it, the storage permission on Android 12 and earlier | The same |
| **UC5 CSV import** (`csv-import`) | Choose a file, check the preview of valid and invalid rows, then import with progress and Cancel. Each row shows its result, including the API's 400 or 409 | None: the app may read only the file that was chosen | The same, with a file filter for `.csv` |
| **UC6 Nearest branch** (`branch-finder`) | The branches sorted by distance; tapping one shows its details | Location, when the page opens. Without it the list stays in alphabetical order | The same, with the Windows location service |
| **UC7 Day report** (`day-report`) | The counts for one day and a list of its parcels, exported as a CSV file | As for the label | The same |

The app's rules for each feature, such as when the scanner counts the same label again or how a photo is stored, are in [MAUI-DESIGN.md, section 3](MAUI-DESIGN.md#the-scanner-and-the-label).

## 6. The theme system

`App.xaml` merges four dictionaries:

| Dictionary | Holds | Used with |
|---|---|---|
| [`Colors.xaml`](src/ApexPost.Branch/Resources/Styles/Colors.xaml) | brand and status colours, the same in both themes | `StaticResource` |
| [`LightTheme.xaml`](src/ApexPost.Branch/Themes/LightTheme.xaml), [`DarkTheme.xaml`](src/ApexPost.Branch/Themes/DarkTheme.xaml) | the same keys with different values, such as `PageBackground`, `Surface` and `TextPrimary` | `DynamicResource` |
| [`Styles.xaml`](src/ApexPost.Branch/Resources/Styles/Styles.xaml) | spacing, sizes, corners, converters and all styles, implicit ones and explicit ones with `BasedOn` | `StaticResource` |

Settings offers **System**, **Light** and **Dark**. [`AppThemes`](src/ApexPost.Branch/Themes/AppThemes.cs) carries out the choice:
- It swaps the theme dictionary. All themed colours are `DynamicResource`s, so the open pages repaint at once.
- It sets `UserAppTheme`, so `AppThemeBinding` and the parts that the platform draws follow as well.
- It stores the choice in `Preferences`. Until the user chooses, it is System.
- With System, `RequestedThemeChanged` reports a change of the device's theme, and the app changes with it while it is open.

**Two exceptions.** The label is black on white in both themes, because a scanner needs the contrast. Android's calendar dialog in the day report takes its colours from the activity and not from the app's dictionaries, so [`BranchDatePickerHandler`](src/ApexPost.Branch/Platforms/Android/BranchDatePickerHandler.cs) gives it the light or dark look that fits.

## 7. What the API does not support

The API was not changed. Where it lacks something, the app keeps the data on the device or works around it:

| Wanted | What the API lacks | What the app does |
|---|---|---|
| Save an intake with its photo, condition and place (UC2) | an endpoint for an intake or a photo | keeps the record and the photo on the device that received the parcel; another device does not show them |
| Mark a parcel as received (UC2) | a status change by branch staff: only couriers may change it | leaves the shipment's status as it is |
| Send a dispatch bag (UC3) | an endpoint for a bag | checks each number with `GET /api/v2/shipments/{trackingNumber}`; the bag and its summary stay in the app, and closing the app loses an open bag |
| Import many shipments (UC5) | an endpoint for more than one shipment | makes one `POST` per row, so a file can be partly imported. That is why it has at most 200 rows |
| Find the nearest branch (UC6) | a list of branches with their places | reads [`branches.json`](src/ApexPost.Branch/Resources/Raw/branches.json), which comes with the app: 10 fictional branches |
| Report on a branch's day (UC7) | the intakes, and a created date on a shipment | counts the intakes of this device only |

The gaps from Weeks 7 and 8 are in [MAUI-DESIGN.md, section 11](MAUI-DESIGN.md#11-what-the-app-cannot-do-because-the-api-does-not-support-it).
