# ApexPost Branch App: design

The Branch App, [`src/ApexPost.Branch`](src/ApexPost.Branch), is a .NET MAUI app for the staff of a post-office branch, built for Android and Windows from one project. Staff sign in, see the totals per status, find a shipment, read its scan history, and create, edit and delete shipments. All its data comes from the existing ApexPost API v2, through the generated typed client `ApexPost.Client`. The API was not changed for it.

How to run it is in the [README](README.md#branch-app-weeks-7-to-9). The screenshots are in [docs/week7-8](docs/week7-8/README.md) and, for Week 9, in [docs/week9](docs/week9/README.md). [WEEK9-DESIGN.md](WEEK9-DESIGN.md) sums up what Week 9 added: the route table, the move to the Community Toolkit, and each use case with its permissions and what it does on Windows.

**Contents:**
1. [Project structure](#1-project-structure)
2. [Handlers: from a XAML control to a native one](#2-handlers-from-a-xaml-control-to-a-native-one)
3. [XAML decisions](#3-xaml-decisions)
4. [Layout per screen](#4-layout-per-screen)
5. [Handler customisations and platform styling](#5-handler-customisations-and-platform-styling)
6. [MVVM](#6-mvvm)
7. [Navigation map](#7-navigation-map)
8. [Screens and API endpoints](#8-screens-and-api-endpoints)
9. [Errors: what the user sees](#9-errors-what-the-user-sees)
10. [Connection and session](#10-connection-and-session)
11. [What the app cannot do, because the API does not support it](#11-what-the-app-cannot-do-because-the-api-does-not-support-it)

## 1. Project structure

```text
src/ApexPost.Branch/
  ApexPost.Branch.csproj   one project, two targets: net10.0-android and net10.0-windows10.0.19041.0
  MauiProgram.cs           builds the app: fonts, services, pages with their ViewModels, routes, handler customisations
  App.xaml(.cs)            resources, theme, sign-in page or Shell
  AppShell.xaml(.cs)       the flyout with its four routes
  Behaviors/               TrackingNumberBehavior, NumericRangeBehavior, and what they share
  Controls/                reusable controls: FormField, StatusBadge, StatCard, ErrorBanner, FloatingBottomBar, CameraScanner,
                           AccessNotice, ShipmentLabel, BarcodeView, IntakeCard, BagCounter
  Converters/              status to colour, status to text, scan type to status, icon to glyph, photo to image,
                           position to text, bag count to colour, CSV row state to colour, metres to a distance
  Handlers/                what is customised on the native controls (the platform halves are under Platforms)
  MarkupExtensions/        StatusColorExtension
  Models/                  Shipment, Scan, SignedInUser and the other types the screens show, and the branch cities
  Navigation/              every route and parameter name, and the navigation service the ViewModels use
  Platforms/Android/       entry point, manifest, network security configuration, handler code and photo code for Android
  Platforms/Windows/       entry point, manifest, handler code and photo code for WinUI
  Resources/               app icon, splash screen, images, fonts, Raw/branches.json, Styles/Colors.xaml, Styles/Styles.xaml
  Services/                IShipmentDataService, its live and its sample version, the API address, error mapping, and
                           what the app needs of the device: permissions, vibration, photos, location, and the
                           intakes kept on it; the open dispatch bag and its limit;
                           choosing a CSV file and reading it; the list of branches; writing the day report
  Themes/                  LightTheme, DarkTheme, and AppThemes, which switches between them
  ViewModels/              one per screen, with ViewModelBase and UserMessages
  Views/                   the pages, and the views that are shown inside them
```

**One project, two platforms.** `TargetFrameworks` names both targets, and each build compiles the shared code once per target. A file under `Platforms/Android` is compiled only for Android, and one under `Platforms/Windows` only for Windows. Icons, images, the splash screen and fonts exist once, under `Resources`; the build makes the sizes and formats each platform needs.

**How the platform differences are kept apart:**

| Difference | Where it is handled |
|---|---|
| Making a photo smaller | a partial class in the same way: [`PhotoService`](src/ApexPost.Branch/Services/PhotoService.cs), with one half per platform folder |
| Native control code | a partial class: [`HandlerCustomisations`](src/ApexPost.Branch/Handlers/HandlerCustomisations.cs) declares the methods, and each platform folder implements its half |
| The address of the API | conditional compilation, `#if ANDROID` / `#elif WINDOWS`, in one file: [`ApiAddress`](src/ApexPost.Branch/Services/ApiAddress.cs). A third platform fails the build until it gets an address |
| Sizes, corner shapes and spacing | `OnPlatform` and `OnIdiom` in XAML |
| Phone or wide window | `AdaptiveTrigger`, by the width of the window and not by platform, so a narrow Windows window gets the phone layout |

**Dependencies.** The project references only `ApexPost.Client`. It knows nothing of the API's own projects or the database.

## 2. Handlers: from a XAML control to a native one

A MAUI control such as `Entry` draws nothing itself. It holds properties, and a **handler** creates the native control and keeps the two in step:

```text
<Entry Text="..."/>  →  Entry (IEntry)  →  EntryHandler  →  Android: AppCompatEditText
                        cross-platform      mapper          Windows: TextBox (WinUI)
```

1. When the page is shown, MAUI finds the handler registered for `Entry` and asks it for the native view (`PlatformView`).
2. The handler's **property mapper** is a table of property name → method. For `Text`, the method sets the text of the native control.
3. When the property changes later, for example through a binding, MAUI runs that one method again.
4. In the other direction, the handler listens to the native control. What the user types is written back to `Entry.Text`, and from there to the ViewModel.

The same page therefore gives a real Android text field and a real Windows text box, with each platform's own keyboard, selection and accessibility. The mapper is also the place to change the native control: code appended to it runs for every `Entry` in the app ([section 5](#5-handler-customisations-and-platform-styling)).

Compared with the renderers of Xamarin.Forms, a handler depends on an interface (`IEntry`) and not on the control class, adds no extra native view around the control, and can be changed by a mapping instead of a subclass.

## 3. XAML decisions

### XAML compilation

The project sets `<MauiXamlInflator>XamlC</MauiXamlInflator>` for every configuration. The compiler (XamlC) turns each page into IL during the build.

- **Mistakes fail the build.** An unknown control or property, or a value of the wrong type, is reported with its file and line. Without compilation, the same mistake shows only when the page is opened.
- **Pages open faster**, because no XAML text is parsed while the app runs.
- **Debug and Release behave the same.** By default, .NET 10 reads the XAML at run time in Debug builds, so this setting matters most during development.

### Resources

| File | Holds | Referenced with |
|---|---|---|
| [`Colors.xaml`](src/ApexPost.Branch/Resources/Styles/Colors.xaml) | the brand and status colours, which are the same in both themes | `StaticResource` |
| [`LightTheme.xaml`](src/ApexPost.Branch/Themes/LightTheme.xaml), [`DarkTheme.xaml`](src/ApexPost.Branch/Themes/DarkTheme.xaml) | the same keys with different values: `PageBackground`, `Surface`, `TextPrimary`, `Primary`, `Danger` and others | `DynamicResource` |
| [`Styles.xaml`](src/ApexPost.Branch/Resources/Styles/Styles.xaml) | converters, spacing, sizes per platform, all styles | `StaticResource` |

`App.xaml` merges them, so every page can use them. Of the two themes, only the one in use stays merged once the app has started.

**`StaticResource` or `DynamicResource`.** What never changes while the app runs, such as spacing, sizes, corners and styles, is looked up once with `StaticResource`. Every themed colour is a `DynamicResource`, which is looked up again when the theme changes.

### Converters

| Converter | From → to | Used for |
|---|---|---|
| `StatusToColor`, `StatusToText` | a status → its colour, its name in words | badges, the status picker and filter |
| `ScanTypeToStatus` | a scan type → the status it leads to | the badges in the scan history |
| `IconToGlyph` | a menu item's icon → its character in the icon font | the flyout |
| `PhotoToImage` | the name of a photo file → its picture, or a placeholder when there is none | the intake form and card |
| `PositionToText` | a position → `18.5204° N, 73.8567° E` | the intake card, the branch finder and the day report |
| `BagCountToColor` | the count of a dispatch bag and its limit → blue, amber from 80 % and red when it is full | the bag's counter |
| `ImportStateToColor` | the state of a CSV row → its colour | the badges of the import page |
| `DistanceToText` | metres → `850 m`, `2.4 km` or `1,175 km` | the branch finder |
| `HasText` (the Toolkit's `IsStringNotNullOrWhiteSpaceConverter`) | a text → whether there is one | showing a message only when there is one |
| `Not` (the Toolkit's `InvertedBoolConverter`) | true → false | content that is hidden while something else shows, and marking a field that is not valid |
| `Exists` (the Toolkit's `IsNotNullConverter`) | a value → whether there is one | the accuracy, which not every device reports |

`HasText` and `Not` replace converters of the app's own, which did the same.

### Styles

- **Implicit** (no key): every `Label`, `Button`, `Entry`, `Editor`, `Picker`, `RadioButton`, `Switch`, `ActivityIndicator` and `ContentPage` has the app's look without asking for it.
- **Explicit** (with a key): `Title`, `Subtitle`, `Caption`, `ErrorText`, `Card`, `FloatingBar`, `OptionGroup`, `SecondaryButton`, `DangerButton`, `IconButton`, `TabButton`.
- **`BasedOn`**: for example `BaseButton` → `SecondaryButton` → `IconButton`. Each style sets only what differs. A style cannot be based on an implicit style by its type in .NET MAUI, so labels and buttons have a named base style that both kinds build on.
- **Visual states**: `BaseButton` defines `PointerOver`, `Pressed` and `Disabled`, so a command that cannot run is visibly disabled.

### Themes

Settings offers **System**, **Light** and **Dark**; until the user chooses, it is System. [`AppThemes`](src/ApexPost.Branch/Themes/AppThemes.cs) does three things:
- It replaces the theme dictionary. Every themed colour is a `DynamicResource`, so the open pages repaint at once, without a restart.
- It sets `UserAppTheme`, which `AppThemeBinding` and the parts drawn by the platform (a picker's list, the keyboard) follow. For System this is `Unspecified`, so `RequestedThemeChanged` reports each change of the device's theme, and the app changes with it while it is open.
- It stores the word `System`, `Light` or `Dark` in the app's .NET MAUI `Preferences` on the device, for the next start.

`SettingsViewModel` does this through `IThemeService`, so it knows no `Application`.

`AppThemeBinding` suits a value that only one style needs: the line around the bottom bar, which is brighter in the dark theme because a shadow hardly shows there. A colour used in many places belongs in the theme dictionaries.

### Markup extensions

| Extension | Example in the app |
|---|---|
| `StaticResource` | `Style="{StaticResource Card}"` |
| `DynamicResource` | `TextColor="{DynamicResource TextPrimary}"` |
| `Binding` with a converter | a badge's colour, through the `StatusToColor` converter |
| `Binding` with `StringFormat` | `{Binding ExpiresAtUtc.LocalDateTime, StringFormat='Signed in until {0:HH:mm}'}` |
| `RelativeSource`, `x:Reference`, `TemplateBinding` | a filter chip or bottom-bar item reaching the command of its page or control; the parts of `FormField` reaching its own properties |
| `x:Static` | `Route="{x:Static nav:Routes.Shipments}"`, so route names and icons are written once |
| `AppThemeBinding` | `{AppThemeBinding Light={StaticResource FloatingLineOnLight}, Dark={StaticResource FloatingLineOnDark}}` |
| `OnPlatform` | `HeightRequest="{OnPlatform Android=52, WinUI=44}"` |
| `OnIdiom` | `FlyoutWidth="{OnIdiom Phone=290, Desktop=250, Default=270}"` |
| **`ext:StatusColor`**, the app's own | `Accent="{ext:StatusColor Delivered}"` on the dashboard's cards |

[`StatusColorExtension`](src/ApexPost.Branch/MarkupExtensions/StatusColorExtension.cs) gives the colour of a fixed status. It reads the same table as the converter, so a status has one colour everywhere. Its value is the `ShipmentStatus` enum and not a resource key, so a misspelled status fails the build.

### The scanner and the label

- [`CameraScanner`](src/ApexPost.Branch/Controls/CameraScanner.xaml) wraps the camera view of the barcode library, `ZXing.Net.Maui.Controls`, with a frame, a status line and the torch. The frame turns green for a shipment and red for a number or code that is not one. It hands each code to a command on the main thread and knows nothing about shipments.
- The camera is asked for when the scanner opens. After a refusal the page says what the camera is for and offers **Allow**; when Android no longer asks, it offers **Open settings** and starts the camera as soon as the user is back. A number can always be typed.
- On Windows the page says that the scanner is not available and offers typing only, because the library does not support the camera there.
- A code counts as a tracking number only when it is exactly one. Any other code is shown as it is.
- [`BarcodeView`](src/ApexPost.Branch/Controls/BarcodeView.cs) draws the QR code and the Code 128 barcode from the library's encoder. The library's own view fails on Windows with an error in its picture buffer. Drawing here also puts every bar on whole pixels.
- The label is black on white in both themes, and leaves out the recipient's name and phone. It can be saved as a picture with the Toolkit's `FileSaver`, to print it.

### Receiving a parcel at the counter

The API has no endpoint for an intake, so its record and photo stay on the device and show on the shipment's details page.
- **Photo.** [`PhotoService`](src/ApexPost.Branch/Services/PhotoService.cs) takes it with `MediaPicker`, turns it upright, makes it smaller and saves it under `AppDataDirectory`. The form shows the size before and after. A retake replaces the old photo only once the new one is there. On Windows the user chooses a picture file.
- **Only the pixels are kept.** The new file has none of what a camera writes into a photo, such as its own location.
- **Place.** "Mark received here" asks for the location, reads it within 15 seconds and saves the intake. It never uses the last known position, which can be hours old. An approximate location is accepted, and the card shows how accurate it is. Settings has the choice between High and Medium accuracy.
- **Without a photo or a place.** Neither is required. When the location is refused, turned off or not found, a message says which, and offers to try again, to open the settings or to save without it.
- **Storage.** [`IntakeStore`](src/ApexPost.Branch/Services/IntakeStore.cs) keeps the records in one JSON file. It writes a new file first and then replaces the old one, so a crash cannot leave half a file. Each save also deletes the photos that belong to no intake and those older than 30 days; the record stays, with the placeholder.

### The dispatch bag

- **Continuous scanning.** With `scanner?purpose=bag` the scanner stays open and the camera goes on after each parcel. Each number is checked with the API before it goes into the bag. The counter shows the live count, such as `3 of 20`.
- **What is rejected.** A number that is already in the bag, a number the API does not know, and a code that is no tracking number. The frame turns red, the device vibrates and a line says why. Duplicates and unknown numbers are counted, and the summary shows both counts.
- **One label, one scan.** A label stays in front of the camera after it was read, and that must not count as a duplicate. [`CameraScanner`](src/ApexPost.Branch/Controls/CameraScanner.xaml.cs) therefore reports the same code as new only after five pictures without it and 1.5 seconds.
- **The limit.** Settings has a limit from 1 to 100; until the user sets one, it is 20. At the limit the scanner stops, and the bag can be closed or a parcel removed.
- **When the server cannot be reached,** the parcel is not added, and the scanner offers to try again.
- **One open bag.** [`DispatchBagStore`](src/ApexPost.Branch/Services/DispatchBagStore.cs) keeps it while the app runs, so leaving the page or signing out does not lose it. It is not written to the device: closing the app does.
- **Closing.** After a confirmation, the whole `DispatchBag` object goes to `bag-summary`, and a new, empty bag is open.

### Importing shipments from a CSV file

- **Choosing.** `FilePicker` offers CSV files only: by the ending `.csv` on Windows, by type on Android. It needs no permission, because the app may read only the file that is chosen. It works the same on both platforms.
- **The file.** The first line names the columns `trackingNumber,recipientName,recipientPhone,recipientAddress,city,weightKg`, in any order. A value with a comma stands in quotation marks. A file has up to 200 rows, because each row is a call of its own.
- **Checking.** [`ShipmentCsv`](src/ApexPost.Branch/Services/ShipmentCsv.cs) finds missing values, a wrong number of values, a tracking number in the wrong form or twice in the file, and a weight that is no number or not from 0.1 to 70 kg. The preview shows these rows in a group of their own, with the line and the reason. The other rules, such as the phone number's, stay with the API.
- **Sending.** The valid rows go to the API one after another, and each one shows its result: Created, or the API's 400 or 409 in words. A switch decides whether the import goes on after a refused row or stops there.
- **Cancel** stops between two rows. A call that is already on its way is finished, because otherwise nobody would know whether its shipment was created. The rows that are left can be imported afterwards.
- **When the server cannot be reached,** the import stops and keeps the rows that are left. If the server had created the last row but its answer was lost, that row gets a 409 the next time and not a second shipment.
- **The sample file** [`samples/shipments.csv`](samples/shipments.csv) has 15 rows: 6 that are not valid, each for another reason, and 9 that are sent. Of those, the API creates 7, refuses one phone number with a 400, and refuses `APX-24000001` with a 409, because the sample shipments contain it. A second import of the same file gets a 409 for the 7 as well.

### Finding a branch

- **The branches** are in [`branches.json`](src/ApexPost.Branch/Resources/Raw/branches.json): 10 fictional branches with their city, address, phone, opening hours, latitude and longitude. The file comes with the app, because the API has no list of branches.
- **Useful at once.** The list shows in alphabetical order while the location is being found. Then it is sorted by `Location.CalculateDistance`, a straight line, and the nearest branch is selected. Tapping a branch shows its details below the list.
- **The location** is asked for when the page opens, with the same accuracy setting and the same 15 seconds as at the counter. It is not stored.
- **Without a location,** the list stays in alphabetical order. A message says whether it was refused, refused for good, turned off or not found, with **Allow**, **Open settings** or **Try again**. This is the same on Windows.

### The day report

- It counts the intakes of one day on this device: how many there are, how many of each condition, and how many have a photo and a location. Below that is a list of the parcels.
- The day is that of the device's clock, although the intakes are stored in UTC. Today is shown first, and an earlier day can be chosen.
- [`DayReportCsv`](src/ApexPost.Branch/Services/DayReportCsv.cs) writes the time, tracking number, condition, latitude, longitude, accuracy and photo (yes or no). The file starts with the mark by which Excel recognises UTF-8. The Toolkit's `FileSaver` lets the user choose the place, on both platforms.
- The notes are not in the file. They are free text, and a spreadsheet would run a text that starts with `=` as a formula.

## 4. Layout per screen

| Screen | Main layout | Why |
|---|---|---|
| Sign in | `ScrollView` with a `VerticalStackLayout` | a short form in one column; it can scroll when the keyboard covers half of a phone |
| Dashboard, cards | `Grid` | four equal cards: 2 × 2 on a phone, one row from 1000 units wide |
| Dashboard, quick actions | `FlexLayout` that wraps | the tiles fill the row and move to the next one when there is no room |
| Shipments | `AbsoluteLayout` over the whole page | the "New shipment" button and the bottom bar float over the list at fixed places |
| Shipments, status filters | `FlexLayout` that wraps | seven chips of different width: one row on a desktop, more on a phone |
| Shipments, list and its rows | `CollectionView` in a `RefreshView`, with a `Grid` per row | only the visible rows exist as controls; pull to refresh; aligned columns. No `ScrollView` around it, because that would turn the virtualisation off |
| Shipment details | `Grid` (`Auto,…,*`) | the header keeps its height, and the content below takes the rest |
| Overview (inside details) | `ScrollView` with a `Grid` | a table of labels and values; the label column is 96 wide on a phone and 180 on a desktop |
| Scan history (inside details) | `CollectionView` with a `Grid` per scan | any number of scans, each with its badge, place and time |
| New and edit shipment | `ScrollView` with a `VerticalStackLayout`; the fields in a `Grid` | two columns on a phone, where only the branch and the city share a row; three from 800 units wide |
| Scanner | `ScrollView` with a `VerticalStackLayout`; the camera and its overlay in one `Grid` | the overlay lies over the picture; the field to type a number stays reachable below it |
| Receive at counter | `ScrollView` with a `VerticalStackLayout` of cards | one step after the other: photo, condition and notes, place. After saving, one card replaces the form |
| Label | `ScrollView` with one `Border` as the paper | the label keeps its size and shape, whatever the window |
| Dispatch bag | `Grid` (`Auto,Auto,*,Auto`) with a grouped `CollectionView` | the counter and the buttons stay in place, and only the list scrolls. Parcels are grouped by city; an `EmptyView` says what to do first |
| Bag summary | `Grid` (`Auto,*,Auto`) with a grouped `CollectionView` | the totals stay above the list |
| Import shipments | `Grid` (`Auto,Auto,*,Auto`) with a grouped `CollectionView` | the file, the progress and the buttons stay in place while the rows scroll. An `EmptyView` names the columns the file needs |
| Find a branch | `Grid` (`Auto,Auto,*,Auto`) with a `CollectionView` | the position stays above the list and the details of the selected branch below it |
| Day report | `Grid` (`Auto,*,Auto`) with a `CollectionView`; the counts in a `FlexLayout` | the four counts stand two by two on a phone and in one row on a desktop |
| Button rows | `HorizontalStackLayout` | a few controls side by side with equal gaps |
| Settings | `ScrollView` with a `Grid` per row | an icon, the label with its value or options, and Sign out on the right |

**Phone and desktop.** From 1000 units wide, the flyout stays open beside the page. Below that, it opens from the menu button. The Windows screenshots `03-dashboard` and `17-narrow-dashboard` show both. A phone in landscape is wide enough for the form's three columns (Android, `23-landscape-new-shipment`).

## 5. Handler customisations and platform styling

All are registered once at start-up in [`HandlerCustomisations`](src/ApexPost.Branch/Handlers/HandlerCustomisations.cs), before the first control exists.

| Control | Android ([code](src/ApexPost.Branch/Platforms/Android/HandlerCustomisations.cs)) | Windows ([code](src/ApexPost.Branch/Platforms/Windows/HandlerCustomisations.cs)) | Why |
|---|---|---|---|
| `Entry` | no underline (the background of the `EditText`) | no frame or background, in any state of the `TextBox` | the app's `FormField` draws one border, the same on both platforms, which turns red on an error |
| `Editor` | the same as `Entry` | the same as `Entry` | the notes of an intake also stand in a `FormField` |
| `Picker` | no underline | no frame; the title is a placeholder and not a header above the box | it lines up with the entries of the form |
| `Button` | no shadow, no capitals | a 3-pixel amber ring on keyboard focus | flat buttons on Android; on a desktop, the Tab key must show where it is |
| `RadioButton` | the circle in the theme's `Primary` colour | the same | MAUI offers only the colour of the text, so the circle kept the platform's own accent colour |
| `Border` | — | the line is moved onto whole pixels | MAUI shifts the drawn line by half its width, and WinUI then blurs it over two pixels |

They use `AppendToMapping`, which runs after MAUI's own mapping, and `ModifyMapping` where MAUI's own step must be replaced (the picker's title). The radio button's code is appended to the mapping of its text colour. That colour is a `DynamicResource`, so the code runs again when the theme changes.

The calendar of a `DatePicker` on Android needs a handler of its own, [`BranchDatePickerHandler`](src/ApexPost.Branch/Platforms/Android/BranchDatePickerHandler.cs), because the dialog is made only when it opens, after every mapping. The handler gives it a light or a dark dialog theme in the app's colours, and colours its buttons, which do not follow that theme. Without it, the calendar has white text on amber, which cannot be read, and it mixes both themes when the app is dark and the device is light.

**Platform styling.** The app follows Material on Android and Fluent on Windows:

| | Android | Windows |
|---|---|---|
| Card corners | 16 | 8 |
| Button corners | 24 | 6 |
| Height of buttons and fields | 48, for a finger | 40, for a mouse |
| Body text | 16 | 14 |
| Flyout rows | 52 high | 44 high |
| A few options to choose from (`OptionGroup`) | below each other | beside each other |

**Reusable controls.** `FormField` (label, border, the input as its content, the error text under it) is used for every input of the sign-in, create and edit forms. `StatusBadge`, `StatCard`, `ErrorBanner`, `FloatingBottomBar`, `CameraScanner`, `AccessNotice`, `ShipmentLabel`, `BarcodeView`, `IntakeCard` and `BagCounter` are the others. Each has bindable properties and knows no ViewModel.

## 6. MVVM

```mermaid
flowchart LR
    View["View<br/>XAML page"] -- "bindings and commands" --> ViewModel["ViewModel<br/>state, commands, validation"]
    ViewModel -- "PropertyChanged,<br/>CanExecuteChanged" --> View
    ViewModel --> Service["IShipmentDataService<br/>ApiShipmentDataService"]
    Service --> Client["IApexPostClient<br/>typed client, generated<br/>from the API's contract"]
    Client -- "HTTPS, JSON,<br/>bearer token" --> Api["ApexPost API v2"]
```

| Part | Responsibility | Does not |
|---|---|---|
| **View** | layout, bindings, visual details such as moving the focus | call the service or decide anything |
| **ViewModel** | state for the screen, commands, validation, error text | know a page or the Shell; the only MAUI types are `IQueryAttributable`, for route parameters, and the name of a permission |
| **Service** | one method per task; turns the API's types into the app's models, and each failure into a `DataServiceException` | know about screens |
| **Typed client** | the HTTP calls, generated from `contracts/v2.json` | — |

**The base classes come from `CommunityToolkit.Mvvm`** since Week 9. Weeks 7 and 8 used the app's own `ObservableObject`, `RelayCommand` and `AsyncRelayCommand`; they remain in the Git history.
- `[ObservableProperty]` generates a property that raises `PropertyChanged` only when its value has changed. `[NotifyPropertyChangedFor]` does the same for a computed property: a new `City` also updates `Branch`.
- `[RelayCommand]` generates a command from a method. While an async command runs it cannot start again, so a double tap on Save cannot create two shipments. `[NotifyCanExecuteChangedFor]` makes the button check again when a property it depends on changes.
- The Toolkit's `EventToCommandBehavior` runs `LoadCommand` when a page appears and `OpenCommand` when a row is selected.
- [`ViewModelBase`](src/ApexPost.Branch/ViewModels/ViewModelBase.cs) runs every call to the service in one place. It sets `IsBusy`, which shows the spinner and disables the commands, catches the failure, puts its text in `ErrorMessage`, and offers `RetryCommand` when trying again makes sense. A second call is ignored while one runs, because the Toolkit's commands do not check `CanExecute` themselves when a control executes them. A command that only moves to another page is guarded too: a command runs as `async void`, so an error there would close the app. Instead the user keeps the screen and sees "Something went wrong in the app". The bottom bar's own command does the same and leaves the user on the page.

**`CanExecute`.** Sign in needs both fields, Save needs every required field, Next and Previous need another page, and no command can start while `IsBusy`. The bound buttons disable themselves.

**Validation.** The app checks what only it can know: that every required field is filled, and that the weight is a number (both `2.5` and `2,5` are understood). The rules for the values themselves, such as the format of a phone number, stay in the API, so there is one set of rules. Its messages appear under the fields, with the field's label in place of the API's name for it, and a message goes away as soon as the user corrects that field.

**Behaviors** mark a mistake while the user still types, before anything is sent. Both are attached to an `Entry`, and the `FormField` around it binds `IsInvalid` to their `IsValid`, which gives the red border and the field's `Hint`. An empty field is not marked. A message from the API takes the place of the hint.

| Behavior | On | What it does |
|---|---|---|
| [`TrackingNumberBehavior`](src/ApexPost.Branch/Behaviors/TrackingNumberBehavior.cs) | the tracking number of the scanner and create forms | makes the text upper case and lets through only `APX-` and eight digits; whoever types just the digits gets the prefix |
| [`NumericRangeBehavior`](src/ApexPost.Branch/Behaviors/NumericRangeBehavior.cs) | the weight, and the bag limit in Settings | invalid when the text is no number, or outside `Minimum` to `Maximum`; with `IsWholeNumber`, also when it has decimals |

A behavior changes the text only after the key press is over, and reads the text and the cursor again at that moment. Changing them during the key press looked right, but on a busy Android device the next digit could land in the wrong place and give another valid number.

The weight's limits, 0.1 to 70 kg, are those in the API's contract. They only give an earlier hint: the form can still be sent, and the API decides.

**The Branch picker.** `ShipmentFormViewModel.Branch` has no value of its own: it is worked out from `City`. Picking a branch sets the city, and typing the name of a branch city selects that branch, so the picker and the City field never disagree.

**Collections.** The list and the scan history are `ObservableCollection`s, so the rows follow the collection without reloading the page.

**One place chooses the data source**, in [`MauiProgram.cs`](src/ApexPost.Branch/MauiProgram.cs):

```csharp
#if SAMPLE_DATA     // dotnet build -p:SampleData=true
services.AddSingleton<IShipmentDataService>(_ => new InMemoryShipmentDataService(TimeSpan.FromMilliseconds(400)));
#else
services.AddSingleton<IShipmentDataService>(_ => new ApiShipmentDataService(new Uri(ApiAddress.Value)));
#endif
```

No page or ViewModel changes with it. This is how the app moved from the sample data of Week 7 to the live API in Week 8.

**Code-behind.** A page's code-behind holds `InitializeComponent`, the `BindingContext` and, in four pages, one visual detail:

| Code-behind | Besides InitializeComponent and the BindingContext |
|---|---|
| every other page, and the three `ContentView`s of the details and the forms | nothing |
| [`SignInPage`](src/ApexPost.Branch/Views/SignInPage.xaml.cs) | the keyboard's Next key moves the focus to the password |
| [`ShipmentsPage`](src/ApexPost.Branch/Views/ShipmentsPage.xaml.cs) | closes a phone's keyboard after a search; the search itself is the ViewModel's `SearchCommand` |
| [`EditShipmentPage`](src/ApexPost.Branch/Views/EditShipmentPage.xaml.cs) | ignores Android's Back button while `IsBusy`, as the arrow in the title bar does |
| [`CsvImportPage`](src/ApexPost.Branch/Views/CsvImportPage.xaml.cs) | the same, while rows are being sent |

The reusable controls under `Controls` are not screens. Their code-behind declares their bindable properties, and `FormField` also scrolls a focused field into view above the keyboard.

**The service container.** [`MauiProgram.cs`](src/ApexPost.Branch/MauiProgram.cs) registers the services, every page and every ViewModel. Shell creates a page from its route, the page gets its ViewModel through its constructor, and the ViewModel gets its services the same way. Weeks 7 and 8 created the pages by hand in `AppShell`, because that brief allowed no container; Week 9 replaces this with URI routes.
- [`App`](src/ApexPost.Branch/App.xaml.cs) sets the theme and shows the first page. `SessionExpired` brings back the sign-in page.
- [`AppShell`](src/ApexPost.Branch/AppShell.xaml.cs) takes the four menu pages from the container and keeps them. With `{DataTemplate views:ShipmentsPage}` in the XAML, Shell discards a page when the user switches to another menu item, so the list lost its filter.

**The flyout header** binds to [`SignedInUser`](src/ApexPost.Branch/Models/SignedInUser.cs) itself: a read-only record of the user name and the time the token expires. It does not change while the Shell exists, because each sign-in creates a new Shell, so a ViewModel would only copy its two values.

## 7. Navigation map

```mermaid
flowchart TD
    SignIn["Sign in"] -- "signed in: the window's page becomes the Shell" --> Dashboard
    subgraph Shell["AppShell"]
        Dashboard -- "//shipments?status=Failed" --> Shipments
        Dashboard -- "//newshipment" --> NewShipment["New shipment"]
        Dashboard -- "//settings" --> Settings
        Shipments -- "//newshipment" --> NewShipment
        Shipments -- "shipment-details?trackingNumber=…" --> Details["Shipment details<br/>Overview | Scan history"]
        Details -- "shipment-edit + Shipment object" --> Edit["Edit shipment"]
        Edit -- "saved: .." --> Details
        Edit -- "deleted: ../.." --> Shipments
        NewShipment -- "created: //shipments?status=all, then shipment-details?…" --> Details
        Details -- "label?trackingNumber=…" --> Label
        Details -- "intake?trackingNumber=…" --> Intake["Receive at counter"]
        Dashboard -- "intake" --> Intake
        Intake -- "scanner?purpose=intake" --> Scanner
        Scanner -- "scanned: .. + ScannedValue" --> Intake
        Dashboard -- "dispatch-bag" --> Bag["Dispatch bag"]
        Bag -- "scanner?purpose=bag" --> Scanner
        Scanner -- "done: .. + ScannedValue (a list)" --> Bag
        Bag -- "closed: ../bag-summary + DispatchBag object" --> Summary["Bag summary"]
        Dashboard -- "csv-import" --> Import["Import shipments"]
        Import -- "//shipments?status=all" --> Shipments
        Dashboard -- "branch-finder" --> Finder["Find a branch"]
        Dashboard -- "day-report" --> Report["Day report"]
        Bar["Bottom bar: Scan"] -- "scanner?purpose=find" --> Scanner
        Scanner -- "found: ../shipment-details?…" --> Details
        Scanner -- "unknown: .., then //newshipment?trackingNumber=…" --> NewShipment
    end
    Settings -- "sign out" --> SignIn
```

| Screen | Flyout | Bottom bar | Stack | Content switching |
|---|:-:|:-:|---|:-:|
| Sign in | | | outside the Shell | |
| Dashboard | ✓ | ✓ | | |
| Shipments | ✓ | ✓ | root of the stack | |
| New shipment | ✓ | | | |
| Settings | ✓ | ✓ | | |
| Shipment details | | | pushed on the list, or in place of the scanner | ✓ |
| Edit shipment | | | pushed on Details | |
| Scanner | | Scan action | pushed on the current page | |
| Label | | | pushed on the details | |
| Receive at counter | | | pushed on the details or the dashboard | |
| Dispatch bag | | | pushed on the dashboard | |
| Bag summary | | | in place of the dispatch bag, so Back goes to the dashboard | |
| Import shipments | | | pushed on the dashboard | |
| Find a branch | | | pushed on the dashboard | |
| Day report | | | pushed on the dashboard | |

- **Two roots.** The window shows either the sign-in page or the Shell. Signing in and out replaces the window's page, so the Back button can never return to a signed-in page after signing out. A 401 on any screen does the same, with the reason on the sign-in page.
- **Flyout.** Four `FlyoutItem`s with the absolute routes `//dashboard`, `//shipments`, `//newshipment` and `//settings`. The header shows who is signed in and until when.
- **Routes.** [`Routes.cs`](src/ApexPost.Branch/Navigation/Routes.cs) holds every name and registers the pages that open on top of another one.
- **Parameters.** A ViewModel receives them through `IQueryAttributable`. The details page gets only the tracking number and reads the shipment itself, so it opens the same way from the list, the scanner and the form. The edit form gets the whole `Shipment` object through `ShellNavigationQueryParameters`, because the details page read it a moment before. The bag summary gets the whole `DispatchBag` in the same way: the back end has no copy it could be read from.
- **Parameters are used once.** On going back, Shell applies a URI's parameters again. The list therefore clears its `status` after reading it; otherwise Back from the details would undo a filter the user has changed since. `ShellNavigationQueryParameters` are not applied again.
- **Results.** The scanner returns what it read with `GoToAsync("..", parameters)`, or replaces itself with `../shipment-details` when it was opened to find a shipment. For a bag it returns the list of the numbers it added; the parcels themselves are in the bag already, so Android's Back button loses nothing.
- **Loading again.** The dashboard, the list and the details load each time they appear, so going back shows the saved changes.
- **Content switching.** The two buttons at the top of the details page swap a `ContentView` inside the page: a `DataTrigger` on the content host in XAML follows the ViewModel's `IsHistoryShown`, so the page subscribes to no event. Nothing is pushed, and both views are created only once.
- **Bottom bar.** `FloatingBottomBar` is the app's own control and not a Shell `TabBar`. It highlights the active page, and the command of the active item cannot run. Scan is an action and not a page of the bar, so it is never highlighted.
- **ViewModels do not know the Shell.** They use [`INavigationService`](src/ApexPost.Branch/Navigation/INavigationService.cs). Before it goes back, it checks that the page is still on top: the user may have opened another one from the menu while a save was running.
- **Back is blocked while an edit is being saved.** Otherwise the user could leave, and not learn that the save failed. The same holds while a CSV import runs; there, Cancel ends it first.

## 8. Screens and API endpoints

| Screen | Endpoint | Note |
|---|---|---|
| Sign in | `POST /api/v2/auth/token` | returns the token and its expiry |
| Dashboard | `GET /api/v2/shipments?page=1&pageSize=1`, four times | once each for `Created`, `InTransit`, `Delivered` and `Failed`; only `totalCount` is used |
| Shipments | `GET /api/v2/shipments?page&pageSize&status&city` | the API filters and pages |
| Shipments, search by number | `GET /api/v2/shipments/{trackingNumber}` | a text that starts with `APX-` opens that shipment; any other text is a city |
| Shipment details, Overview | `GET /api/v2/shipments/{trackingNumber}` | |
| Shipment details, Scan history | `GET /api/v2/shipments/{trackingNumber}/scans` | oldest first |
| New shipment | `POST /api/v2/shipments` | |
| Edit shipment, details | `PUT /api/v2/shipments/{trackingNumber}` | only if a detail was changed |
| Edit shipment, status | `PATCH /api/v2/shipments/{trackingNumber}/status` | only if the status was changed, after the details. The API refuses it with 403 ([section 11](#11-what-the-app-cannot-do-because-the-api-does-not-support-it)) |
| Edit shipment, delete | `DELETE /api/v2/shipments/{trackingNumber}` | after a confirmation; the API allows it only while the status is `Created` |
| Scanner, to find a shipment | `GET /api/v2/shipments/{trackingNumber}` | a 404 offers to create the shipment |
| Label | `GET /api/v2/shipments/{trackingNumber}` | the label shows the number, the city and the weight |
| Receive at counter | `GET /api/v2/shipments/{trackingNumber}` | only to check the number; the intake itself stays on the device |
| Dispatch bag, each scan | `GET /api/v2/shipments/{trackingNumber}` | a 404 rejects the number; the answer gives the city and the weight |
| Bag summary | none | everything it shows is in the `DispatchBag` object |
| Import shipments | `POST /api/v2/shipments` | one call per valid row; a 400 or 409 is shown at its row |
| Find a branch | none | the branches come with the app |
| Day report | none | the intakes are on the device |
| Settings | none | shows the user, the API address, the end of the device ID, the theme, the location accuracy and the bag limit |

## 9. Errors: what the user sees

[`ApiErrors`](src/ApexPost.Branch/Services/ApiErrors.cs) turns each failed call into one kind of `DataServiceException`, and [`UserMessages`](src/ApexPost.Branch/ViewModels/UserMessages.cs) holds every text. A page shows it in its `ErrorBanner`.

| Response | What the user sees | Screenshot |
|---|---|---|
| 400 | "Please correct the marked fields.", and the API's message under each field | `11-create-400-validation` |
| 401 on signing in | "The user name or password is incorrect." | `02-sign-in-401-wrong-password` |
| 401 on any other call | back to the sign-in page: "Session expired. Please sign in again." | `21-session-expired-401` |
| 403 | "You don't have permission to do this." If the details were saved before it: "The details were saved. The status was not changed." | `14-edit-403-forbidden` |
| 404 | "Shipment not found." | `07-shipments-404-not-found` |
| 409 | the API's own sentence: the tracking number already exists, a Delivered or Failed shipment can no longer be edited, or only a `Created` shipment can be deleted | `12-create-409-duplicate`, `24-edit-409-delivered`, `25-delete-409-in-transit` |
| 429 | "Too many attempts. Wait a minute, then try again." | `22-sign-in-429-too-many-attempts` |
| None: the device cannot store the session | "This device cannot store your sign-in safely. Restart it and try again." | — |
| 500 and others | "The server had a problem. Please try again." | — |
| No connection, or no answer in 30 seconds | "Can't reach the server. Check the connection and try again.", with a "Try again" button | `20-server-unreachable` |

## 10. Connection and session

| App on | Address | Why |
|---|---|---|
| Windows | `https://localhost:7245/` | the API runs on the same PC, and its development certificate is trusted there |
| Android emulator | `http://10.0.2.2:5245/` | `10.0.2.2` is the PC as the emulator sees it; its own `localhost` is the emulated phone. The emulator does not trust the PC's development certificate |
| Android phone on a USB cable | `http://localhost:5245/` | `adb reverse tcp:5245 tcp:5245` makes this port of the phone lead to the PC. The phone does not trust the development certificate either |

**Plain HTTP is a development exception, and a narrow one.** `network_security_config.xml` allows it for `10.0.2.2` and `localhost` only, and only Debug builds use that file. [`AuthTokenHandler`](src/ApexPost.Branch/Services/AuthTokenHandler.cs) refuses to send the password or the token over plain HTTP to any other machine. A real deployment needs an HTTPS address in `ApiAddress`.

**The token is in the device's secure storage** since Week 10, so closing the app no longer signs the user out. The API's tokens last one hour; the next call after that gets a 401 and leads to the sign-in page. [WEEK10-DESIGN.md](WEEK10-DESIGN.md#1-secure-storage) describes the storage and what happens when it fails.

## 11. What the app cannot do, because the API does not support it

| Wanted | What the API offers | What the app does |
|---|---|---|
| Change a shipment's status as branch staff | `PATCH …/status` is for couriers only, and the sign-in endpoint issues only admin tokens | the edit page has the status picker and sends the call. The API's 403 is shown in words, and the saved details are kept |
| "Today's shipments" on the dashboard | a shipment has no created date, and there is no filter by date | the first card counts the `Created` shipments, which are awaiting pickup, and opens that list. This is the closest the API can give; a real "today" needs a created date and a date filter in the API |
| A summary for the dashboard | no such endpoint | four list calls with `pageSize=1`, sent together |
| Record that a parcel was received at the counter | no endpoint for an intake, a photo or a place | the record and the photo stay on the device that received the parcel; another device does not show them |
| Create many shipments at once | no endpoint for more than one shipment | one call per row, so a file is not saved as a whole: some rows can be created and others refused |
| Find the nearest branch | no list of branches with their places | the app has its own list; a new branch needs a new version of the app |
| Report on the parcels a branch received | no endpoint for intakes | the report covers this device only; a branch with two devices has two reports |
| Send a dispatch bag to the back end | no endpoint for a bag | the bag and its summary exist only in the app that filled it, and closing it changes no shipment |
| Choose a branch for a shipment | a shipment has no branch, and there is no list of branches | the form has a Branch picker with the cities that have a branch, kept in one place in the app ([`BranchCities`](src/ApexPost.Branch/Models/BranchCities.cs)). Picking one only fills in City, where any other city can still be typed, and the API checks the city as before (`26-create-branch-picker`) |
| Search by name or part of a number | filters for status and city only | a full tracking number opens its shipment; other text filters by city |
| The status "Booked" | the first status is `Created` | the app uses the API's names |
| A status for a new shipment | `POST /api/v2/shipments` takes no status; every new shipment starts as `Created` | the new shipment form has no status picker. The edit form has it (`13-edit`, and `18-edit-status-picker` on Android) |
| A 403 for Delete | `DELETE` needs the Admin role, and the sign-in endpoint issues only admin tokens, so the API never refuses the app a delete with 403 | the app would show the same "You don't have permission to do this." as for the status (`14-edit-403-forbidden`). The 409 for a delete is shown in `25-delete-409-in-transit` |
