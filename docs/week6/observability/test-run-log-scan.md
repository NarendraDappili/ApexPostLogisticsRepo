# What a full test run writes to the log files

The API and Web test hosts run in Development with the real Serilog configuration. Their log files therefore go to each test project's output folder, `bin/Release/net10.0/logs/`, which is git-ignored. These files hold everything the test suites typed into the apps: passwords, bearer tokens, partner keys, recipient names and addresses, and staff emails. That makes them a second check on top of the capture tests. A whole run's files were searched for each of those values, counting the lines that contain it.

## Before the fix (first S5 run, 2026-12-14)

All values were absent except one:

| Searched for | Lines |
|---|---|
| `admin@example.test` | **8** |

Every match was an `Error` event from `Microsoft.EntityFrameworkCore.Update`. Its exception (`@x`) read `Cannot insert duplicate key row in object 'dbo.Staff' with unique index 'UX_Staff_Email'. The duplicate key value is (admin@example.test).` The Web suite's duplicate-email tests produce this error on purpose. The property masking can't reach an exception's text, so this became finding SF-16 in [SECURITY-FINDINGS.md](../../../SECURITY-FINDINGS.md).

## After the fix (full local CI run, 1,395 tests, 2026-12-14)

The files totalled 20 MB for Web, 1.6 MB for the API and 0.8 MB for Specs.

| Searched for | What it is | Lines |
|---|---|---|
| `test-only-password` | The Web test staff password | 0 |
| `a-wrong-password-for-logging` | A refused sign-in's password | 0 |
| `logging-check-password`, `duplicate-email-password`, `new-clerk-password` | Passwords typed into the staff admin form | 0 |
| `Bearer ey`, `eyJhbGci` | Any bearer token or JWT | 0 |
| `Ama Mensah`, `12 Harbour Road`, `7946 0000` | The API tests' recipient name, address and phone | 0 |
| `Test Administrator`, `Test Clerk` | Staff names | 0 |
| `admin@example.test`, `ADMIN@example.test`, `logging.check@` | Staff emails | 0 |
| `duplicate key value is (` | A database error quoting a value | 0 |
| `duplicate key value is ***` | The same error, masked | 5 |

The partner keys are random for each test process, so they can't be searched for afterwards. They are covered by the capture tests, which run in the same process as the keys.
