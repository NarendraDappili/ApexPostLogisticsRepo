# Week 10: Offline Counter, Push Alerts and Legacy Migration, design

How the Week 10 parts of ApexPost work. The decisions behind them are in [DECISIONS-W10.md](DECISIONS-W10.md), the assessment of the legacy app is in [MIGRATION-ASSESSMENT.md](MIGRATION-ASSESSMENT.md), and the API side is in [API-NOTES.md](API-NOTES.md#idempotency-key).

## 1. Secure storage

The Branch app keeps two values in `SecureStorage` and nowhere else:

| Value | Written | Removed |
|---|---|---|
| The session: access token, user name and end time, as one value | after signing in | on signing out, before the next sign-in, on a 401, and when it cannot be read |
| The device ID: a random GUID | on the first launch | never by the app; uninstalling it removes the ID |

On Android both are encrypted with a key that the Android Keystore protects, on Windows with the key of the Windows user.

| Class | What it does |
|---|---|
| [`TokenStorageService`](src/ApexPost.Branch/Services/TokenStorageService.cs) | The only class that reads, writes or removes the token |
| [`AuthTokenHandler`](src/ApexPost.Branch/Services/AuthTokenHandler.cs) | Reads the token for each request and puts it in the `Authorization` header. It keeps no copy |
| [`DeviceIdService`](src/ApexPost.Branch/Services/DeviceIdService.cs) | Makes the device ID once. Settings shows its last six characters |

**Starting the app.** `App` reads the session before it shows a page: with a session the app opens signed in, without one the sign-in page opens. A session that has run out is not removed on the device. Only the API decides that it has ended, with a 401 on the next call, so the app still opens without a network.

**Two differences from the brief's wording.** The API issues no refresh token, so there is none to store: after an hour the user signs in again. And there was nothing to move out of `Preferences`, because in Weeks 7 to 9 the token was only ever in memory. `Preferences` holds the theme, the location accuracy and the bag limit, which are not secret.

### When the storage fails

The storage can stop working, for example when the keys of the device have changed. Then nothing in it can be read any more.

| What happens | What the app does |
|---|---|
| Reading throws, or returns something that is not a session | The session is removed and the sign-in page opens |
| It happens while the app is open | The next call is not sent. The session ends, and the sign-in page says "Session expired. Please sign in again.", also without a network |
| Writing throws | The storage is emptied and the value is written once more |
| Writing throws again | Signing in stops with "This device cannot store your sign-in safely. Restart it and try again." The token is not kept anywhere else instead |
| The device ID is lost | A new one is made. Changes sent earlier keep the old one in the database |

Checked by damaging the stored values and the key on the Android emulator, and by damaging and write-protecting the file on Windows. The app never crashed, and the next sign-in worked and was remembered.

### Android backup

| Setting | Covers |
|---|---|
| `android:allowBackup="false"` | Android's backup to the cloud, on every version |
| [`data_extraction_rules.xml`](src/ApexPost.Branch/Platforms/Android/Resources/xml/data_extraction_rules.xml), which excludes everything | The transfer to a new phone. From Android 12 on, `allowBackup="false"` alone does not stop it on every phone |

Everything is excluded, not only the file of the secure storage. That file would be useless on another phone, because its key never leaves the first one, and restoring it is a known cause of the failures above. The rest of the app's data belongs to the branch and not to the owner of the phone, and the API has the original.

## 2. OWASP Mobile Top 10: M1, M9 and M10

| Risk | What could go wrong here | What deals with it |
|---|---|---|
| **M1** Improper credential usage | A password or key in the code or the repository | The app contains neither. `google-services.json` is git-ignored; only [a sample with placeholders](src/ApexPost.Branch/Platforms/Android/google-services.sample.json) is committed |
| | The password stays on the device | [`SignInViewModel`](src/ApexPost.Branch/ViewModels/SignInViewModel.cs) sends it once and empties the field. Only the token is stored |
| | The token is sent to someone else | [`AuthTokenHandler`](src/ApexPost.Branch/Services/AuthTokenHandler.cs) sends the password and the token only over HTTPS. The exceptions are the device itself and, in Debug builds, the emulator's address of the PC |
| | The token outlives the session | [`ApiShipmentDataService`](src/ApexPost.Branch/Services/ApiShipmentDataService.cs) removes it on signing out and on a 401 |
| **M9** Insecure data storage | The token can be read from the app's files | [`TokenStorageService`](src/ApexPost.Branch/Services/TokenStorageService.cs) keeps it in `SecureStorage` only |
| | The app's data leaves the phone in a backup or a transfer | [`AndroidManifest.xml`](src/ApexPost.Branch/Platforms/Android/AndroidManifest.xml) and [`data_extraction_rules.xml`](src/ApexPost.Branch/Platforms/Android/Resources/xml/data_extraction_rules.xml) |
| | The token is in a log or an error message | `StoredSession` prints only the user name. A storage failure is logged by its type, without its message. [`UserMessages`](src/ApexPost.Branch/ViewModels/UserMessages.cs) holds the texts that the user sees |
| **M10** Insufficient cryptography | Home-made encryption, or a key in the code | The app encrypts nothing itself. `SecureStorage` uses AES-256 with a Keystore key on Android, and Windows' data protection (DPAPI) |
| | A device ID that can be guessed or that identifies the phone | [`DeviceIdService`](src/ApexPost.Branch/Services/DeviceIdService.cs) uses a random GUID, not a hardware number |

After signing in, signing out and damaging the storage on the emulator, neither the device's log nor the app's files contained the password or the token in readable form.
