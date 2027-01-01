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
| 8 | `ListView`, `ViewCell` | 5 | `DeliveriesPage.xaml` (42 to 75) | Obsolete in C#, **silent in XAML** | `CollectionView` in a `RefreshView`, because pull to refresh was part of `ListView` | By hand |
| 9 | `Application.MainPage` | 3 | `App.xaml.cs` (15), `DeliveriesViewModel.cs` (32), `DeliveryDetailsViewModel.cs` (23) | Obsolete CS0618 | `CreateWindow`, and Shell navigation in the ViewModels | By hand |
| 10 | `*AndExpand` | 7 | `DeliveriesPage.xaml` (50, 61, 70, 81), `DeliveryDetailsPage.xaml` (31, 39, 45) | Obsolete in C#, **silent in XAML** | `Grid` with a `*` row or column | By hand |
| 11 | `DependencyService` | 3 | `DeliveriesViewModel.cs` (22), `DeliveryDetailsViewModel.cs` (21, 34) | **Silent** | Constructor injection, registered in `MauiProgram` | By hand |
| 12 | `FormsAppCompatActivity`, `Forms.Init`, `LoadApplication`, `Platform.Init` | 5 | `MainActivity.cs` (14, 20, 22, 24, 29) | Removed with the Xamarin packages | `MauiAppCompatActivity`, `MainApplication` and `MauiProgram` | By hand, or partly by the tool |
| 13 | XAML namespace `xamarin.com/schemas/2014/forms` | 3 | `App.xaml` (2), `DeliveriesPage.xaml` (2), `DeliveryDetailsPage.xaml` (2) | The page does not build | `http://schemas.microsoft.com/dotnet/2021/maui` | Upgrade Assistant |
| 14 | `Xamarin.*` in C# | 17 | 11 files | Does not build | Implicit usings of .NET MAUI | Upgrade Assistant |
| 15 | Old project format | 1 project | `ApexPost.Courier.Android.csproj` | Not supported by the .NET 10 SDK | SDK style, one project | Upgrade Assistant |

**The silent ones are the risk.** A build without errors does not mean the migration is finished: `Frame`, `ListView`, `*AndExpand` in XAML and `DependencyService` build without a warning. They are checked with `git grep` at the end, and not only by the build.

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
