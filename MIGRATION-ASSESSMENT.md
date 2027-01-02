# Migration assessment: ApexPost Courier

ApexPost Courier is a Xamarin.Forms 5 app for couriers. Microsoft ended support for the Xamarin SDKs on 1 May 2024, and Google Play requires a newer Android target than Xamarin.Android can build. The app cannot be updated until it runs on .NET MAUI.

This assessment was made before any code was changed. The original is in [legacy/apexpost-courier-legacy](legacy/apexpost-courier-legacy) and stays as it is. It cannot be built with the .NET 10 SDK, so it was assessed by reading its code and project files.

**What the app does.** It has one feature, Today's deliveries. A list shows 6 deliveries from an embedded JSON file, with a header for the device, the number left, a clock and the connection. A details page has Mark as delivered and Share summary.

**How to repeat the counts.** Run every command in this folder:

```powershell
cd legacy/apexpost-courier-legacy
```

`git grep -c` prints the number of matching **lines** per file. The totals below are the sums of those numbers.

## D-1 Inventory

### Projects

| Project | Target framework | Project format | Contents |
|---|---|---|---|
| `ApexPost.Courier` | `netstandard2.0` | SDK style | Pages, ViewModels, model, converter, service interfaces, JSON data |
| `ApexPost.Courier.Android` | `v13.0` (`TargetFrameworkVersion`, Xamarin.Android) | Old format, with every file listed by hand | `MainActivity`, three service implementations, Android resources |

There is no iOS project. The Android manifest has package `com.apexpost.courier`, version code 12, version name 1.4.2, minimum SDK 21 and target SDK 33.

Commands:

```powershell
git grep -n -e "<TargetFramework" -- "*.csproj"
git grep -n -e "<Project " -- "*.csproj"
```

### Counts

| What | Count | Where | Command |
|---|---|---|---|
| Pages | 2 | `DeliveriesPage`, `DeliveryDetailsPage` | `git grep -l "<ContentPage" -- "*.xaml"` |
| ViewModels | 2, and 1 base class | `DeliveriesViewModel`, `DeliveryDetailsViewModel`; `BaseViewModel` | `git ls-files "*ViewModel.cs"` |
| `DependencyService.Get` | 3 | `DeliveriesViewModel` 1, `DeliveryDetailsViewModel` 2 | `git grep -c "DependencyService.Get"` |
| `DependencyService.Register` | 0 | | `git grep -c "DependencyService.Register"` |
| `[assembly: Dependency]` | 3 | One in each Android service | `git grep -c "assembly: Xamarin.Forms.Dependency"` |
| `MessagingCenter` calls | 2 | 1 `Subscribe` in `DeliveriesViewModel`, 1 `Send` in `DeliveryDetailsViewModel` | `git grep -c "MessagingCenter\."` |
| `MessagingCenter.Unsubscribe` | 0 | The subscription is never removed | `git grep -c "MessagingCenter.Unsubscribe"` |
| Custom renderers | 0 | | `git grep -c "ExportRenderer"` |

A count of 0 prints nothing.

## D-2 Dependency audit

The versions are from the two project files. "Uses" counts lines in `.cs` and `.xaml` files.

| Package | Version | Uses | Status in .NET MAUI | What happens | Risk | Reason |
|---|---|---|---|---|---|---|
| Xamarin.Forms | 5.0.0.2662 | Whole app | Replace | `Microsoft.Maui.Controls` 10.0.110 | **High** | Every page and ViewModel depends on it, and some of its APIs no longer exist (D-3) |
| Xamarin.Essentials | 1.8.1 | Connectivity, file share, permissions set-up | Built in | Remove the package. `Connectivity`, `Share` and `FileSystem` are part of .NET MAUI | **Low** | The same classes and methods under new namespaces |
| Xamarin.CommunityToolkit | 2.0.6 | 4 lines in `DeliveriesPage.xaml` | Replace | `CommunityToolkit.Maui` 16.0.0 | **Medium** | The two converters and the behavior used here exist in 16.0.0, but the XAML namespace is different. Versions 17 and later need .NET 11 |
| Newtonsoft.Json | 13.0.3 | 11 lines in 2 files | Works, but not needed | Remove. `System.Text.Json` is part of .NET | **Low** | One file is read and nothing is written. The attribute names change, and `System.Text.Json` is case-sensitive, so each `JsonPropertyName` must match the file |
| Acr.UserDialogs | 7.2.0.564 | 5 lines in 2 files | This version has no .NET MAUI target. 9.2.2 supports Android, iOS and Mac Catalyst, but not Windows | Remove. An `ActivityIndicator` bound to `IsBusy` shows the loading state | **Medium** | The loading state moves from code into the page, and the `UserDialogs.Init` call in `MainActivity` goes too |

**Added:** `CommunityToolkit.Mvvm` 8.4.2, for `WeakReferenceMessenger` in place of `MessagingCenter`.

The choice for the last three packages is decision D7 in `DECISIONS-W10.md`.

Commands:

```powershell
git grep -n "PackageReference" -- "*.csproj"
git grep -c -e "xct:" -e "xmlns:xct" -- "*.xaml"
git grep -c -e "Newtonsoft" -e "JsonConvert" -e "JsonProperty" -e "JsonIgnore" -- "*.cs"
git grep -c "UserDialogs" -- "*.cs"
```

## D-3 Breaking changes

The column **In MAUI 10** is not taken from memory. Each old API was compiled in a small test project against `Microsoft.Maui.Controls` 10.0.110:

- **Error**: the code does not build.
- **Obsolete**: it builds with a warning.
- **Silent**: it builds without any warning, so only a search finds it.

**Who** is the expectation before the tool was run, based on [Microsoft's list of what the Upgrade Assistant changes](https://learn.microsoft.com/dotnet/maui/migration/upgrade-assistant). That list has project files, packages and namespaces, but no API changes. Step E-2 compares it with the real result.

| # | Old code | Lines | File (line numbers) | In MAUI 10 | Replacement | Who |
|---|---|---|---|---|---|---|
| 1 | `MessagingCenter` | 2 | `DeliveriesViewModel.cs` (35), `DeliveryDetailsViewModel.cs` (20) | **Error** CS0122: no longer public | `WeakReferenceMessenger` | By hand |
| 2 | `RelativeLayout` | 10 | `DeliveriesPage.xaml` (19 to 40) | **Error** XC0000: exists only in the Compatibility namespace | `Grid` | By hand |
| 3 | `Device.BeginInvokeOnMainThread` | 2 | `DeliveriesViewModel.cs` (86, 108) | Obsolete CS0618 | `MainThread.BeginInvokeOnMainThread`, or `IDispatcher` | By hand |
| 4 | `Device.StartTimer` | 1 | `DeliveriesViewModel.cs` (84) | Obsolete CS0618 | `IDispatcherTimer` | By hand |
| 5 | `Device.RuntimePlatform`, `Device.iOS` | 1 | `DeliveriesPage.xaml.cs` (16) | Obsolete CS0618 | `DeviceInfo.Platform`. There is no iOS app, so the block can go | By hand |
| 6 | `Color.FromHex` | 3 | `StatusToColorConverter.cs` (14, 16, 18) | Obsolete CS0618 | `Color.FromArgb` | By hand |
| 7 | `Frame` | 5 | `App.xaml` (16), `DeliveriesPage.xaml` (59, 66), `DeliveryDetailsPage.xaml` (16, 26) | Obsolete in C#, **silent in XAML** | `Border` with a `RoundRectangle`, and a `Shadow` for `HasShadow` | By hand |
| 8 | `ListView`, `ViewCell` | 5 | `DeliveriesPage.xaml` (42 to 75) | Obsolete CS0618. In XAML it warns only when the list has an `x:Name`, as it does here | `CollectionView` in a `RefreshView`, because pull to refresh was part of `ListView` | By hand |
| 9 | `Application.MainPage` | 3 | `App.xaml.cs` (15), `DeliveriesViewModel.cs` (32), `DeliveryDetailsViewModel.cs` (23) | Obsolete CS0618 | `CreateWindow`, and Shell navigation in the ViewModels | By hand |
| 10 | `*AndExpand` | 7 | `DeliveriesPage.xaml` (50, 61, 70, 81), `DeliveryDetailsPage.xaml` (31, 39, 45) | Obsolete in C#, **silent in XAML** | `Grid` with a `*` row or column | By hand |
| 11 | `DependencyService` | 3 | `DeliveriesViewModel.cs` (22), `DeliveryDetailsViewModel.cs` (21, 34) | **Silent** | Constructor injection, registered in `MauiProgram` | By hand |
| 12 | `FormsAppCompatActivity`, `Forms.Init`, `LoadApplication`, `Platform.Init` | 5 | `MainActivity.cs` (14, 20, 22, 24, 29) | Removed with the Xamarin packages | `MauiAppCompatActivity`, `MainApplication` and `MauiProgram` | By hand, or partly by the tool |
| 13 | XAML namespace `xamarin.com/schemas/2014/forms` | 3 | `App.xaml` (2), `DeliveriesPage.xaml` (2), `DeliveryDetailsPage.xaml` (2) | The page does not build | `http://schemas.microsoft.com/dotnet/2021/maui` | Upgrade Assistant |
| 14 | `Xamarin.*` in C# | 17 | 11 files | Does not build | Implicit usings of .NET MAUI | Upgrade Assistant |
| 15 | Old project format | 1 project | `ApexPost.Courier.Android.csproj` | Not supported by the .NET 10 SDK | SDK style, one project | Upgrade Assistant |

**The silent ones are the risk.** A build without errors does not mean the migration is finished: `Frame` and `*AndExpand` in XAML and `DependencyService` build without a warning. They are checked with `git grep` at the end, and not only by the build.

Commands:

```powershell
git grep -c "MessagingCenter\." -- "*.cs"
git grep -c "RelativeLayout" -- "*.xaml"
git grep -c "Device.BeginInvokeOnMainThread" -- "*.cs"
git grep -c "Device.StartTimer" -- "*.cs"
git grep -c "Device.RuntimePlatform" -- "*.cs"
git grep -c "Color.FromHex" -- "*.cs"
git grep -c -e "<Frame" -e "TargetType=.Frame" -- "*.xaml"
git grep -c -e "<ListView" -e "ViewCell" -- "*.xaml"
git grep -c "MainPage" -- "*.cs"
git grep -c "AndExpand" -- "*.xaml"
git grep -c "DependencyService\." -- "*.cs"
git grep -c -e "FormsAppCompatActivity" -e "Forms.Init" -e "LoadApplication" -e "Platform.Init" -e "Platform.OnRequest" -- "*.cs"
git grep -c "xamarin.com/schemas/2014/forms" -- "*.xaml"
git grep -c "Xamarin\." -- "*.cs"
```

Use `-n` in place of `-c` to see the line numbers.

### Problems in the old code that the migration should not copy

| Problem | Where |
|---|---|
| The `MessagingCenter` subscription and the `ConnectivityChanged` handler are never removed | `DeliveriesViewModel.cs` (35, 50) |
| Pages and ViewModels create each other with `new`, so nothing can be injected | `App.xaml.cs` (15), `DeliveriesViewModel.cs` (32), `DeliveriesPage.xaml.cs` (14), `DeliveryDetailsPage.xaml.cs` (12) |
| `DeliveryStore` is a static class, so it cannot be replaced or injected | `DeliveryStore.cs` (11) |

## D-4 Framework mapping

| Area | Xamarin.Forms | .NET MAUI |
|---|---|---|
| XAML namespace | `http://xamarin.com/schemas/2014/forms` | `http://schemas.microsoft.com/dotnet/2021/maui` |
| XAML namespace `x:` | `http://schemas.microsoft.com/winfx/2009/xaml` | The same |
| Toolkit in XAML | `http://xamarin.com/schemas/2020/toolkit` | `http://schemas.microsoft.com/dotnet/2022/maui/toolkit` |
| C#, controls | `Xamarin.Forms` | `Microsoft.Maui`, `Microsoft.Maui.Controls`, `Microsoft.Maui.Graphics` for colours |
| C#, XAML | `Xamarin.Forms.Xaml` | `Microsoft.Maui.Controls.Xaml` |
| C#, device features | `Xamarin.Essentials` | `Microsoft.Maui.Networking`, `Microsoft.Maui.Storage`, `Microsoft.Maui.Devices`, `Microsoft.Maui.ApplicationModel` and `Microsoft.Maui.ApplicationModel.DataTransfer` |
| Services | `DependencyService` with `[assembly: Dependency]` | `builder.Services` in `MauiProgram`, received through the constructor |
| Messages | `MessagingCenter` | `WeakReferenceMessenger` of CommunityToolkit.Mvvm |
| Main thread and timer | `Device` | `MainThread`, `IDispatcher` |
| Platform | `Device.RuntimePlatform` | `DeviceInfo.Platform` |
| Start of the app | `MainActivity` calls `Forms.Init` and `LoadApplication` | `MauiProgram.CreateMauiApp` |
| First page | `Application.MainPage` | `Application.CreateWindow` |
| Project structure | One shared project and one project per platform: three with Android and iOS, two here because there is no iOS project | One project, with the platform code in `Platforms/` |
| Icon and splash screen | A PNG for each screen density in the Android project | One `MauiIcon` and one `MauiSplashScreen` |
| App id and version | `AndroidManifest.xml` | `ApplicationId`, `ApplicationDisplayVersion` and `ApplicationVersion` in the project file |

The namespaces follow Microsoft's [Manually upgrade a Xamarin.Forms app](https://learn.microsoft.com/dotnet/maui/migration/multi-project-to-multi-project#namespace-changes).

## E-2 What the Upgrade Assistant changed

The tool (version 1.0.518) ran on a copy of the legacy app, on the branch `week10-ua-automated`, in `migration/automated`. Its output is one commit, unchanged. The full console output is in [upgrade-assistant-log.txt](docs/week10/upgrade-assistant-log.txt).

| Project | Result |
|---|---|
| `ApexPost.Courier` | Converted: 15 steps succeeded, 0 failed, 9 skipped. 10 files changed (62 lines added, 47 removed) and 1 file added |
| `ApexPost.Courier.Android` | Not converted, no file changed. The tool could not open the project, because `Xamarin.Android.CSharp.targets` is not installed with Visual Studio 2026 |

Commands, in `migration/automated`:

```powershell
upgrade-assistant upgrade ApexPost.Courier\ApexPost.Courier.csproj --non-interactive -o Inplace -f net10.0
upgrade-assistant upgrade ApexPost.Courier.Android\ApexPost.Courier.Android.csproj --non-interactive -o Inplace -f net10.0-android
git diff --stat
```

What changed in `ApexPost.Courier`:

| Area | Before | After |
|---|---|---|
| Project format | SDK style | SDK style, with `UseMaui`, `SingleProject`, `ImplicitUsings`, `OutputType` and five `SupportedOSPlatformVersion` lines added |
| Target frameworks | `netstandard2.0` | `net10.0-ios`, `net10.0-android`, `net10.0` and `net10.0-windows10.0.19041.0` |
| Packages removed | Xamarin.Forms 5.0.0.2662, Xamarin.Essentials 1.8.1, Xamarin.CommunityToolkit 2.0.6 | |
| Packages added | | CommunityToolkit.Maui 16.0.0 |
| Packages kept | Newtonsoft.Json 13.0.3, Acr.UserDialogs 7.2.0.564 | Newtonsoft.Json 13.0.4, Acr.UserDialogs 7.2.0.564 |
| C# namespaces | `Xamarin.Forms`, `Xamarin.Forms.Xaml`, `Xamarin.Essentials` | `Microsoft.Maui`, `Microsoft.Maui.Controls`, `Microsoft.Maui.Controls.Compatibility`, `Microsoft.Maui.Controls.Xaml`, `Microsoft.Maui.Networking`, in 6 files |
| XAML namespaces | `xamarin.com/schemas/2014/forms`, `xamarin.com/schemas/2020/toolkit` | `schemas.microsoft.com/dotnet/2021/maui` in 3 files, `schemas.microsoft.com/dotnet/2022/maui/toolkit` in 1 file |
| APIs | `Color.FromHex`, `RelativeLayout` | `Color.FromArgb` (3 lines), `compatibility:RelativeLayout` |
| New file | | `MauiProgramExtensions.cs`, which registers the app for a start-up project |
| Comments | | A `TODO` above `Device.StartTimer` and above `Device.RuntimePlatform`. The code below them is the same |

**Compared with the expectation in D-3.** Two changes expected by hand were made by the tool: `Color.FromHex` (6), and `RelativeLayout` (2), which it kept in the Compatibility namespace instead of replacing it with a `Grid`. Three expected from the tool were not made for the Android project: its project format (15), its `Xamarin.*` namespaces (part of 14) and its `MainActivity` (12).

## E-3 What the Upgrade Assistant left

The automated result was built as it was. The full output is in [build-automated.txt](docs/week10/build-automated.txt).

```powershell
dotnet build ApexPost.Courier.sln --nologo -tl:off
```

**Result: 21 errors and 69 warnings.** The shared project is built four times, once for each target framework, so 5 places in the code give 20 of the errors. The Android project gives the other one.

The first 20 errors, in the order of the build:

| Code | In the first 20 | In total | Where | What it means |
|---|---|---|---|---|
| CS0122 | 8 | 8 | `DeliveriesViewModel.cs` (37), `DeliveryDetailsViewModel.cs` (22) | `MessagingCenter` still exists in .NET MAUI 10 but is no longer public, so the app cannot use it |
| CS0246 | 7 | 8 | `MauiProgramExtensions.cs` (15, twice) | The type `AppShell` does not exist. The tool's new file expects a Shell, but this app uses a `NavigationPage` |
| CS1061 | 4 | 4 | `MauiProgramExtensions.cs` (10) | `UseMauiCommunityToolkit` is not found. The package is there, but the tool's new file has no `using CommunityToolkit.Maui;` |
| MSB4019 | 1 | 1 | `ApexPost.Courier.Android.csproj` (85) | A build file of Xamarin.Android is missing. The project is still in the old format and cannot be built |

The warnings:

| Code | Count | What it means |
|---|---|---|
| CS0618 | 40 | An obsolete API: `Application.MainPage`, `Device.StartTimer`, `Device.BeginInvokeOnMainThread`, `Device.RuntimePlatform`, `Device.iOS`, `ListView` |
| CS0612 | 20 | The class `Device` itself is obsolete |
| MA002 | 8 | `UseMaui` no longer adds the package `Microsoft.Maui.Controls`; the project should name it |
| NU1503 | 1 | The Android project was skipped in the restore, because of its old format |

**What the build does not show.** These are still in the shared project and give no message:

| Old code | Lines left |
|---|---|
| `DependencyService` | 3 |
| `Frame` | 5 |
| `*AndExpand` | 7 |
| `RelativeLayout`, now from the Compatibility namespace | 10 |
| `Acr.UserDialogs` | 3 |

The counts are also a minimum: the compiler stops at these errors, so problems behind them may show only after they are fixed.

## E-4 Automated vs manual

The automated result is on the branch `week10-ua-automated`, in `migration/automated`. The manual one is a new .NET MAUI project in [migration/ApexPost.Courier](migration/ApexPost.Courier), with the shared code and the three Android services copied in.

### The two project files

Comments are left out, and the repeated conditions are shortened to the platform name.

<table>
<tr><th>Automated (shared project only)</th><th>Manual (the whole app)</th></tr>
<tr><td>

```xml
<TargetFrameworks>
  net10.0-ios;net10.0-android;net10.0;
  net10.0-windows10.0.19041.0
</TargetFrameworks>
<OutputType>Library</OutputType>
<RootNamespace>ApexPost.Courier</RootNamespace>
<UseMaui>True</UseMaui>
<SingleProject>true</SingleProject>
<ImplicitUsings>enable</ImplicitUsings>

<SupportedOSPlatformVersion>
  android 21.0, ios 11.0,
  maccatalyst 13.1,
  windows 10.0.19041.0, tizen 6.5
</SupportedOSPlatformVersion>

<EmbeddedResource
  Include="Data\deliveries.json" />

<PackageReference
  Include="Newtonsoft.Json"
  Version="13.0.4" />
<PackageReference
  Include="Acr.UserDialogs"
  Version="7.2.0.564" />
<PackageReference
  Include="CommunityToolkit.Maui"
  Version="16.0.0" />
```

</td><td>

```xml
<TargetFrameworks>
  net10.0-android;
  net10.0-windows10.0.19041.0
</TargetFrameworks>
<OutputType>Exe</OutputType>
<RootNamespace>ApexPost.Courier</RootNamespace>
<UseMaui>true</UseMaui>
<SingleProject>true</SingleProject>
<ImplicitUsings>enable</ImplicitUsings>
<Nullable>enable</Nullable>
<MauiXamlInflator>SourceGen</MauiXamlInflator>

<ApplicationTitle>ApexPost Courier</ApplicationTitle>
<ApplicationId>com.apexpost.courier</ApplicationId>
<ApplicationDisplayVersion>2.0.0</ApplicationDisplayVersion>
<ApplicationVersion>13</ApplicationVersion>
<WindowsPackageType>None</WindowsPackageType>

<SupportedOSPlatformVersion>
  android 21.0, windows 10.0.17763.0
</SupportedOSPlatformVersion>

<MauiIcon ... Color="#1F3A5F" />
<MauiSplashScreen ... Color="#1F3A5F" />
<MauiImage Include="Resources\Images\*" />
<MauiFont Include="Resources\Fonts\*" />
<EmbeddedResource
  Include="Data\deliveries.json" />

<PackageReference
  Include="Microsoft.Maui.Controls"
  Version="$(MauiVersion)" />
<PackageReference
  Include="CommunityToolkit.Maui"
  Version="16.0.0" />
<PackageReference
  Include="CommunityToolkit.Mvvm"
  Version="8.4.2" />
```

</td></tr>
</table>

### The differences

| | Automated | Manual |
|---|---|---|
| Structure | Two projects, as before: a library and the Android project | One project, with the platform code in `Platforms/` |
| Can it start as an app? | No. The shared project is a library, and the Android project was not converted | Yes, once the code is updated |
| Target frameworks | 4, two of them (iOS and plain `net10.0`) without an app that uses them | 2: Android and Windows |
| App id and version | Still in the old `AndroidManifest.xml` | In the project file. The id is the old one; version code 13 follows the old 12 |
| Icon and splash screen | Still one PNG for each screen density | `MauiIcon` and `MauiSplashScreen` |
| Old packages | Newtonsoft.Json and Acr.UserDialogs kept | None |
| `Microsoft.Maui.Controls` | Not named (warning MA002) | Named |
| Namespaces | Updated by the tool | Still to do |
| First build | 21 errors: 20 in the shared project (5 places, built for 4 frameworks) and 1 for the Android project | 34 errors, for Android only, because no namespace was updated yet |
| Errors caused by | Missing types, and an API that is no longer public | The old namespaces and the three old packages |

The two error counts do not measure the same thing: the tool had already updated the namespaces, and it left the Android project out.

### Which one was continued with

**The manual project**, because it gives a cleaner project that is easier to maintain. This is decision D6 in `DECISIONS-W10.md`.

## E-5 Namespaces and old APIs

These commands run in the root of the repository, not in the legacy folder.

```powershell
git grep -n "Xamarin\." -- "*.cs" "*.xaml" "*.csproj" ":!legacy"
```

**Result: no lines.** No C#, XAML or project file outside `legacy/` uses a `Xamarin.*` namespace or package.

The same search over all files, `git grep -n "Xamarin\." -- ":!legacy"`, finds text only:

| File | Why the word is there |
|---|---|
| `MIGRATION-ASSESSMENT.md`, `DECISIONS-W10.md` | They describe the old code |
| `docs/week10/upgrade-assistant-log.txt`, `docs/week10/build-automated.txt` | The output of the Upgrade Assistant, and the build of its result |
| `MAUI-DESIGN.md` | Week 7 and 8: compares handlers with the renderers of Xamarin.Forms |

What replaced each old API, with the numbers of D-3:

| # | Old | New | Where |
|---|---|---|---|
| 1 | `MessagingCenter` | `WeakReferenceMessenger` and the record `DeliveryCompletedMessage` | Both ViewModels |
| 2 | `RelativeLayout` | `Grid` with columns `*,80` | Header of `DeliveriesPage.xaml` |
| 3 | `Device.BeginInvokeOnMainThread` | `MainThread.BeginInvokeOnMainThread` for the connection. The clock does not need it, because its timer already runs on the main thread | `DeliveriesViewModel.cs` |
| 4 | `Device.StartTimer` | `IDispatcherTimer`, from the injected `IDispatcher`. It stops when the page closes | `DeliveriesViewModel.cs` |
| 5 | `Device.RuntimePlatform` | Removed: it was for iOS, and there is no iOS app. The platform name and version come from `DeviceInfo` | `AndroidDeviceInfoService.cs`, `WindowsDeviceInfoService.cs` |
| 6 | `Color.FromHex` | `Color.FromArgb` | `StatusToColorConverter.cs` |
| 7 | `Frame` | `Border` with a `RoundRectangle` and a `Shadow` | `App.xaml` (style `CardBorder`), both pages |
| 8 | `ListView` | `CollectionView` in a `RefreshView` | `DeliveriesPage.xaml` |
| 9 | `Application.MainPage` | `CreateWindow` with a Shell. The ViewModels navigate through `INavigationService` | `App.xaml.cs`, `ShellNavigationService.cs` |
| 10 | `*AndExpand` | `Grid` with a `*` row or column | Both pages |
| 11 | `DependencyService` | Constructor injection, see F-1 | `MauiProgram.cs` |
| 12 | `Forms.Init`, `LoadApplication` | `MauiProgram.CreateMauiApp` | `MauiProgram.cs` |
| 13, 14 | The Xamarin namespaces | `http://schemas.microsoft.com/dotnet/2021/maui` in all 4 XAML files of the app, and implicit usings in C#. `Platforms/Windows/App.xaml` is a WinUI file and has the WinUI namespace | All files |
| | `Acr.UserDialogs` | `ActivityIndicator` bound to `IsBusy` | `DeliveriesPage.xaml` |
| | `Newtonsoft.Json` | `System.Text.Json` | `DeliveryStore.cs`, `Delivery.cs` |

Some of these build without a warning (see D-3), so they were searched for too. This also gives no lines:

```powershell
git grep -n -e "<Frame" -e "TargetType=.Frame" -e "<ListView" -e "RelativeLayout" -e "AndExpand" -e "MessagingCenter" -e "FromHex" -e "MainPage" -e "Device\.Be" -e "Device\.St" -e "Device\.Run" -e "UserDialogs" -e "Newtonsoft" -- "migration/*.cs" "migration/*.xaml" "migration/*.csproj"
```

### The final build

```powershell
dotnet build migration/ApexPost.Courier.slnx --nologo -tl:off --no-incremental
```

**Result: 0 errors and 0 warnings**, for Android and Windows. The full output is in [build-final.txt](docs/week10/build-final.txt).

**Packages.** The project names three: `Microsoft.Maui.Controls`, `CommunityToolkit.Maui` and `CommunityToolkit.Mvvm`. Xamarin.Forms, Xamarin.Essentials and Xamarin.CommunityToolkit are gone. `dotnet list package --include-transitive` still shows names such as `Xamarin.AndroidX.Core`. Those are Google's AndroidX libraries for .NET, which .NET MAUI itself needs on Android and which are still maintained under their old name.

### Does it behave as the legacy app did?

Checked on an Android 16 emulator and on Windows 11:

| What | Android | Windows |
|---|---|---|
| The list loads the 6 deliveries, ordered by due time | Yes | Yes |
| The header shows the device, the number left and a running clock | Yes | Yes |
| The header changes between Online and Offline | Yes, with airplane mode | Not tested: shows Online |
| Pull to refresh loads the list again | Yes | Not tested |
| Mark as delivered updates the row and the number left, and goes back | Yes | Yes |
| A delivered one cannot be marked again | Yes | Yes |
| The short message after marking | Yes | Not shown on the test machine, see below |
| Share summary opens the share sheet with the text file | Yes | The file is saved and the share window opens, see below |

The legacy app had no Windows version, so Windows is new. Two limits were found on the Windows test machine, which runs every app as administrator:

- Windows says that it has no notifications for the app, and the toolkit's toast is a Windows notification. At first this closed the app. `WindowsToastService` now asks Windows first, and leaves the message out when there are none.
- The share window opens, and then `ShellExperienceHost.exe`, a part of Windows, stops. The app keeps running.

## F-1 DependencyService removed

```powershell
git grep -n -e "DependencyService" -e "assembly: *Dependency" -e "assembly: *Xamarin" -- "*.cs" "*.xaml" ":!legacy"
```

**Result: no lines.** The legacy app had 3 lookups and 3 registrations.

| Legacy lookup | Now |
|---|---|
| `IDeviceInfoService` in `DeliveriesViewModel` | A parameter of the constructor |
| `IToastService` and `IFileShareService` in `DeliveryDetailsViewModel` | Parameters of the constructor |
| `[assembly: Dependency]` in the three Android services | Registered in `MauiProgram.AddPlatformServices`, with one class for Android and one for Windows |
