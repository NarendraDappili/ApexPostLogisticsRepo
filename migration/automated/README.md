# ApexPost Courier (legacy Xamarin.Forms app)

This is the courier app that ApexPost ran before .NET MAUI. In Week 10 you assess it, upgrade it with the .NET Upgrade Assistant, and finish the migration to .NET MAUI 10 by hand.

**Don't change anything in this folder.** Copy it, or work on a branch, so the original stays available for your assessment.

## The feature: today's deliveries

The app has one feature with two pages.

1. **Today's deliveries.** The header shows the courier's device, how many deliveries are left, a live clock and whether the phone is online. The list shows each delivery's tracking number, recipient, due time and a coloured status badge. Pull down to reload. Tap a delivery to open it.
2. **Delivery details.** The recipient, address, weight, due time and status. **Mark as delivered** updates the status, shows a short message, updates the list and goes back. **Share summary** saves a text file and opens the Android share sheet.

The deliveries come from `Data/deliveries.json`, which is built into the app, so no API or login is needed.

## Solution layout

| Project | Type | Contents |
| --- | --- | --- |
| `ApexPost.Courier` | .NET Standard 2.0 library | Pages, view models, model, converter, service interfaces, the JSON data |
| `ApexPost.Courier.Android` | Xamarin.Android app (old project format) | `MainActivity`, Android implementations of the three services, Android resources |

## Packages

| Package | Version |
| --- | --- |
| Xamarin.Forms | 5.0.0.2662 |
| Xamarin.Essentials | 1.8.1 |
| Xamarin.CommunityToolkit | 2.0.6 |
| Newtonsoft.Json | 13.0.3 |
| Acr.UserDialogs | 7.2.0.564 |

## Building the original

You can't build this solution with Visual Studio 2026 or the .NET 10 SDK, because the Xamarin workloads are no longer available. That is expected: assess it by reading the code and project files, then build the migrated .NET MAUI version.
