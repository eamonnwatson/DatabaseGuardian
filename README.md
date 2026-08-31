# DatabaseGuardian

DatabaseGuardian checks for Snowflake schema drift by comparing:

- **Expected SQL definitions** stored in a GitHub repository
- **Actual objects** discovered in a Snowflake environment

It produces per-object comparison results and can send a summary email report.

## What it does

DatabaseGuardian:

1. Reads expected object definitions (`.sql`) from GitHub
2. Reads actual object metadata/DDL from Snowflake
3. Normalizes and compares definitions
4. Classifies each object as `Match`, `Modified`, `Missing`, `Unexpected`, `NotChecked`, or `Error`
5. Sends an optional email summary of drifted objects

## Solution structure

- `src/DatabaseGuardian.Core` - comparison models, normalization, hashing, diffing, and drift detection service
- `src/DatabaseGuardian.GitHub` - expected-object provider backed by GitHub API
- `src/DatabaseGuardian.Snowflake` - actual-object provider backed by Snowflake
- `src/DatabaseGuardian.Notification` - email notification service
- `src/DatabaseGuardian.Console` - runnable CLI host (`DBGuardian`)
- `tests/*` - xUnit test projects

## Requirements

- .NET SDK 10
- Access to a Snowflake environment
- Access to a GitHub repository containing SQL object definitions
- SMTP server details (if email notifications are enabled)

## Expected SQL repository layout

The GitHub provider expects SQL files in this structure:

`{RootPath}/{Database}/{Schema}/{ObjectTypePlural}/{ObjectName}.sql`

Examples:

- `warehouse/SALES/PUBLIC/Tables/ORDERS.sql`
- `warehouse/SALES/PUBLIC/Views/ORDER_SUMMARY.sql`
- `warehouse/SALES/PUBLIC/Procedures/REFRESH_ORDERS.sql`

Supported object types:

- Procedures
- Functions
- Views
- Tables
- Tasks
- Streams
- Sequences
- Stages
- Pipes

## Configuration

The console app loads settings from a SecretStore file.

Default secret file path:

- `%USERPROFILE%/.secretstore`

You can override path/password via command-line options (see **Running**).

Minimum configuration shape:

```json
{
  "ConnectionStrings": {
    "Snowflake-Test": "<snowflake-connection-string>"
  },
  "GitHub": {
    "PersonalAccessToken": "<optional-pat>",
    "RepositoryOwner": "<owner>",
    "RepositoryName": "<repo>",
    "GitRef": "main",
    "RootPath": "warehouse",
    "DatabaseFilterMode": "Include",
    "Databases": [ "SALES" ],
    "Schemas": [ "PUBLIC" ],
    "ObjectTypes": [ "Table", "View", "Procedure" ]
  },
  "Notification": {
    "Enabled": true,
    "SmtpHost": "smtp.example.com",
    "SmtpPort": 587,
    "EnableSsl": true,
    "SmtpUsername": "<optional-username>",
    "SmtpPassword": "<optional-password>",
    "FromAddress": "guardian@example.com",
    "ToAddresses": [ "dba@example.com" ],
    "SubjectPrefix": "DatabaseGuardian Drift Report",
    "MaxChangePreviewLength": 1200
  }
}
```

## Running

From repository root:

```bash
dotnet run --project src/DatabaseGuardian.Console -- --secretfile "C:\path\to\.secretstore" --secretpassword "<password>"
```

Useful options:

- `--secretfile` / `-sf` - secret store file path
- `--secretpassword` / `-sp` - secret store password
- `--include-all-definitions` / `-iad` - compare all objects instead of only recently altered objects
- `--verbose` / `-v` - enable debug logging

## Build and test

```bash
dotnet build
dotnet test
```

## Notes

- The console app assembly name is `DBGuardian`.
- Drift detection uses a default lookback of the last 24 hours unless `--include-all-definitions` is specified.
- If notifications are disabled or incompletely configured, drift checking still runs; only email delivery is skipped.
