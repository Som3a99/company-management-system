# Tests.UI — Playwright End-to-End Tests

This project contains browser-based end-to-end (E2E) tests using **Microsoft.Playwright** for the CompanyFlow ERP application.

## Prerequisites

- .NET 8.0 SDK
- Node.js (used by Playwright CLI to install browsers)
- A running instance of the CompanyFlow ERP application

## Setup

### 1. Install the project

```bash
dotnet restore Tests.UI/Tests.UI.csproj
```

### 2. Install Playwright browsers

After building the project, run the Playwright browser installation script:

```bash
# Build first so the Playwright tooling is available
dotnet build Tests.UI/Tests.UI.csproj

# Install browsers (Chromium, Firefox, WebKit)
pwsh Tests.UI/bin/Debug/net8.0/playwright.ps1 install
# or on Linux/macOS:
# ./Tests.UI/bin/Debug/net8.0/playwright.sh install
```

### 3. Configure environment variables

| Variable | Default | Description |
|---|---|---|
| `BASE_URL` | `http://localhost:5000` | URL of the running application |
| `CEO_EMAIL` | `ceo@companyflow.com` | CEO seed account email |
| `CEO_PASSWORD` | `Admin@123456!` | CEO seed account password |
| `HEADLESS` | `true` | Set to `false` to show browser window |

## Running Tests

### Run all UI tests

```bash
BASE_URL=http://localhost:5000 dotnet test Tests.UI/Tests.UI.csproj --filter "Category=UI"
```

### Run a specific test class

```bash
dotnet test Tests.UI/Tests.UI.csproj --filter "FullyQualifiedName~LoginTests"
```

### Run headless (CI mode)

```bash
HEADLESS=true BASE_URL=http://localhost:5000 dotnet test Tests.UI/Tests.UI.csproj
```

### Run with visible browser (debug mode)

```bash
HEADLESS=false BASE_URL=http://localhost:5000 dotnet test Tests.UI/Tests.UI.csproj
```

## Test Coverage

| Test File | Scenarios |
|---|---|
| `LoginTests.cs` | Valid login, invalid credentials, empty form, logout, unauthenticated redirect |
| `DepartmentTests.cs` | Index page load, create department, duplicate code validation |
| `ProjectTests.cs` | Index page load, create form, form validation |
| `TaskBoardTests.cs` | Kanban board load, column rendering |
| `ReportingTests.cs` | Dashboard load, unauthenticated redirect, export buttons |

## CI Integration

In CI, the UI tests require the application to be running. Add this to your workflow:

```yaml
- name: Start application
  run: dotnet run --project ERP.PL/ERP.PL.csproj &
  env:
    ASPNETCORE_URLS: http://localhost:5000

- name: Wait for application
  run: |
    for i in {1..30}; do
      curl -sf http://localhost:5000/Account/Login && break
      sleep 2
    done

- name: Run UI tests
  run: |
    pwsh Tests.UI/bin/Release/net8.0/playwright.ps1 install --with-deps chromium
    dotnet test Tests.UI/Tests.UI.csproj --configuration Release --logger "trx"
  env:
    BASE_URL: http://localhost:5000
    HEADLESS: "true"
```

## Notes

- UI tests are **integration-level** tests — they require a running application and database
- They are **NOT** included in the standard unit test run (`Tests/Tests.csproj`)
- The seed test accounts must be present in the database (run the application once to trigger seeding)
- UI tests are **slower** than unit tests — prefer unit tests for logic coverage
