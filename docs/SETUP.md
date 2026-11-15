# Setup Guide: Visual Studio 2026
### WidgetCo Online Store PoC, starting from a Blank Solution

> **Historical document.** This is the original guide used to create the empty solution in Visual Studio.
> The project has since moved on (VS Code, .NET 10 isolated Functions, a different Cosmos emulator setup).
> For running the project today, follow the [README](../README.md) instead.

Work through the steps **in order**. Each step ends with a ✅ check. Don't move on until the check passes.

When you reach the end, milestone **M0** from the AI brief is done.

---

## Step 0: Check your starting point

**0.1 Check the solution name and location.**
In **Solution Explorer** (View → Solution Explorer), the top item should be **Solution 'WidgetCo'**. Right-click it → **Open Folder in File Explorer**. The path should be `C:\dev\WidgetCo` (or another folder **without spaces and not in OneDrive**).

> If the name or folder is different, the easiest fix is to start over: close Visual Studio, delete the folder, and create it again with **File → New → Project → Blank Solution**, name `WidgetCo`, location `C:\dev\`.

**0.2 Check the workloads.**
Go to **Tools → Get Tools and Features...**. These two must be ticked: **ASP.NET and web development** and **Azure development**. If one is missing, tick it, click **Modify**, and wait for it to finish.

✅ The solution is called `WidgetCo`, it's in a folder without spaces, and both workloads are installed.

---

## Step 1: Make two solution folders

Right-click **Solution 'WidgetCo'** → **Add → New Solution Folder** → name it `src`.
Do it again → name it `tests`.

✅ Solution Explorer shows a `src` folder and a `tests` folder.

---

## Step 2: Add the 3 Class Library projects

Do this 3 times, once for each name below.

1. Right-click the **`src`** folder → **Add → New Project...**
2. Search for **Class Library**, pick the **C#** one (not Visual Basic), and click **Next**.
3. **Project name:** see the list below.
   **Location:** `C:\dev\WidgetCo\src` (type `\src` at the end!)
4. Click **Next** → **Framework: .NET 10.0 (Long Term Support)** → **Create**.
5. Delete the `Class1.cs` file in the new project (right-click → Delete).

The names:
- `WidgetCo.Domain`
- `WidgetCo.Application`
- `WidgetCo.Infrastructure`

✅ Three projects under `src`, with no `Class1.cs` files.

---

## Step 3: Add the Web API project

1. Right-click **`src`** → **Add → New Project...** → search for **ASP.NET Core Web API** (C#) → **Next**
2. **Name:** `WidgetCo.Api`, **Location:** `C:\dev\WidgetCo\src` → **Next**
3. Fill in the settings exactly like this:

| Setting | Value |
|---|---|
| Framework | **.NET 10.0 (Long Term Support)** |
| Authentication type | **None** |
| Configure for HTTPS | ✅ |
| Enable container support | ❌ |
| Enable OpenAPI support | ✅ |
| Do not use top-level statements | ❌ |
| **Use controllers** | ✅ ← important |
| Enlist in Aspire orchestration | ❌ |

4. **Create**

✅ `WidgetCo.Api` has a `Controllers` folder with `WeatherForecastController.cs`. Leave it there for now; it's useful for the test run in Step 9.

---

## Step 4: Add the Azure Functions project

1. Right-click **`src`** → **Add → New Project...** → search for **Azure Functions** → **Next**
2. **Name:** `WidgetCo.Functions`, **Location:** `C:\dev\WidgetCo\src` → **Next**
3. Settings:

| Setting | Value |
|---|---|
| Functions worker | **.NET 10.0 Isolated (Long Term Support)** ← never "in-process" |
| Function | **Queue trigger** |
| Use Azurite for runtime storage account | ✅ |
| Enable container support | ❌ |
| Connection string setting name | `AzureWebJobsStorage` |
| Queue name | `orders-place` |

4. **Create**
5. Rename the generated function file (e.g. `Function1.cs`) to **`ProcessPlaceOrder.cs`**. When Visual Studio asks whether to rename the class too, click **Yes**.

✅ `WidgetCo.Functions` contains `Program.cs`, `host.json`, `local.settings.json` and `ProcessPlaceOrder.cs`.

> You'll add the other two functions (`ProcessShipOrder`, `ProjectOrderProcessing`) in M3. Your AI assistant will guide you through that.

---

## Step 5: Add the 4 test projects

Do this 4 times:

1. Right-click the **`tests`** folder → **Add → New Project...** → search for **xUnit Test Project** (C#) → **Next**
2. **Name:** see below, **Location:** `C:\dev\WidgetCo\tests` (type `\tests`!)
3. **Framework: .NET 10.0** → **Create**
4. Delete `UnitTest1.cs`

The names:
- `WidgetCo.Domain.Tests`
- `WidgetCo.Application.Tests`
- `WidgetCo.Api.Tests`
- `WidgetCo.Functions.Tests`

✅ 5 projects under `src`, 4 under `tests`.

---

## Step 6: Connect the projects (project references)

To add a reference: right-click the project → **Add → Project Reference...** → tick the boxes → **OK**.

| Right-click this project | Tick these |
|---|---|
| WidgetCo.Application | WidgetCo.Domain |
| WidgetCo.Infrastructure | WidgetCo.Application |
| WidgetCo.Api | WidgetCo.Application, WidgetCo.Infrastructure |
| WidgetCo.Functions | WidgetCo.Application, WidgetCo.Infrastructure |
| WidgetCo.Domain.Tests | WidgetCo.Domain |
| WidgetCo.Application.Tests | WidgetCo.Application |
| WidgetCo.Api.Tests | WidgetCo.Api |
| WidgetCo.Functions.Tests | WidgetCo.Functions |

> This is your **N-tier** structure: Domain ← Application (business) ← Infrastructure (data). **Never** let Application reference Infrastructure. That rule is what keeps everything loosely coupled and testable.

✅ All the references above are added.

---

## Step 7: Install the NuGet packages

Open **Tools → NuGet Package Manager → Package Manager Console**. Copy the whole block below, paste it into the console, and press Enter. It takes a few minutes.

```powershell
Install-Package MediatR -Version 12.5.0 -ProjectName WidgetCo.Application
Install-Package FluentValidation -ProjectName WidgetCo.Application
Install-Package FluentValidation.DependencyInjectionExtensions -ProjectName WidgetCo.Application

Install-Package Microsoft.EntityFrameworkCore.SqlServer -ProjectName WidgetCo.Infrastructure
Install-Package Microsoft.EntityFrameworkCore.Design -ProjectName WidgetCo.Infrastructure
Install-Package Microsoft.Azure.Cosmos -ProjectName WidgetCo.Infrastructure
Install-Package Azure.Storage.Blobs -ProjectName WidgetCo.Infrastructure
Install-Package Azure.Storage.Queues -ProjectName WidgetCo.Infrastructure
Install-Package Azure.Data.Tables -ProjectName WidgetCo.Infrastructure
Install-Package Azure.Identity -ProjectName WidgetCo.Infrastructure

Install-Package Scalar.AspNetCore -ProjectName WidgetCo.Api
Install-Package Microsoft.EntityFrameworkCore.Design -ProjectName WidgetCo.Api

Install-Package Microsoft.Azure.Functions.Worker.Extensions.CosmosDB -ProjectName WidgetCo.Functions

foreach ($p in "WidgetCo.Domain.Tests","WidgetCo.Application.Tests","WidgetCo.Api.Tests","WidgetCo.Functions.Tests") {
  Install-Package NSubstitute -ProjectName $p
  Install-Package Shouldly -ProjectName $p
}
Install-Package Microsoft.AspNetCore.Mvc.Testing -ProjectName WidgetCo.Api.Tests
```

> **MediatR must stay on version 12.5.0.** If Visual Studio later offers to "update" it to 13 or higher, **don't**. Newer versions need a license key.

✅ Right-click WidgetCo.Application → **Manage NuGet Packages** → **Installed** tab shows MediatR **12.5.0**.

---

## Step 8: Add the repo files using the Terminal

Open **View → Terminal**. It opens in `C:\dev\WidgetCo`. If it's somewhere else, type `cd C:\dev\WidgetCo` first.

Paste these blocks **one at a time**.

**8.1 Git, .gitignore and SDK version:**
```powershell
git init
dotnet new gitignore
dotnet new globaljson --sdk-version 10.0.100 --roll-forward latestFeature
Add-Content .gitignore "`n# Secrets: never commit`nlocal.settings.json`n.env`n*.pfx`n*.pem"
```

**8.2 Shared build settings (`Directory.Build.props`):**
```powershell
@'
<Project>
  <PropertyGroup>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <LangVersion>latest</LangVersion>
  </PropertyGroup>
  <PropertyGroup Condition="$(MSBuildProjectDirectory.Contains('\src\'))">
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
</Project>
'@ | Set-Content Directory.Build.props
```

**8.3 Docker files** (local Storage, SQL Server and Cosmos DB). **Change the password** to your own: at least 8 characters with upper case, lower case, a digit and a symbol.
```powershell
"SA_PASSWORD=Change_Me_123!" | Set-Content .env

@'
services:
  azurite:
    image: mcr.microsoft.com/azure-storage/azurite
    command: azurite --blobHost 0.0.0.0 --queueHost 0.0.0.0 --tableHost 0.0.0.0 --loose
    ports: ["10000:10000", "10001:10001", "10002:10002"]
    volumes: ["azurite-data:/data"]

  sqlserver:
    image: mcr.microsoft.com/mssql/server:2022-latest
    environment:
      ACCEPT_EULA: "Y"
      MSSQL_SA_PASSWORD: ${SA_PASSWORD}
    ports: ["1433:1433"]
    volumes: ["sql-data:/var/opt/mssql"]

  cosmos:
    image: mcr.microsoft.com/cosmosdb/linux/azure-cosmos-emulator:vnext-latest
    command: ["--protocol", "https"]
    ports: ["8081:8081", "1234:1234"]

volumes:
  azurite-data:
  sql-data:
'@ | Set-Content docker-compose.yml
```

**8.4 Start Docker.** Open **Docker Desktop** first and wait until it says it's running. Then:
```powershell
docker compose up -d
docker compose ps
```

> **Port 10000 already in use?** Visual Studio has its own built-in Azurite, which may already be running. In that case, delete the `azurite:` block (5 lines) from `docker-compose.yml` and use the Visual Studio one. Both work with `UseDevelopmentStorage=true`.

✅ `docker compose ps` shows the containers as *running*, and http://localhost:1234 opens the Cosmos Data Explorer in your browser.

> The Cosmos emulator needs a trusted HTTPS certificate before your C# code can connect to it. **You don't have to fix that now.** It comes up in M2, and your AI assistant has the instructions (or you'll use the real Azure Cosmos account instead).

---

## Step 9: Build and do a test run

**9.1 Build:** **Build → Rebuild Solution** (or `Ctrl+Shift+B`).
✅ The bottom of the Output window says `Rebuild All: 9 succeeded, 0 failed`.

> If you get errors about warnings being treated as errors, copy the error text into your AI assistant.

**9.2 Tests:** **Test → Test Explorer** → click **Run All** (the double play button).
✅ It runs without errors (0 tests is fine for now).

**9.3 Start the API and Functions together:**
1. Right-click **Solution 'WidgetCo'** → **Configure Startup Projects...**
2. Choose **Multiple startup projects**, set **WidgetCo.Api** → *Start* and **WidgetCo.Functions** → *Start*, then **OK**.
3. Press **F5**.

✅ A browser or console opens for the API, and a black console window for the Functions host shows `ProcessPlaceOrder: queueTrigger`. Stop with **Shift+F5**.

> Windows Firewall pop-up? Click **Allow**.

---

## Step 10: Azure account (nothing gets created yet)

In the **Terminal**:
```powershell
winget install Microsoft.AzureCLI
```
**Close and reopen the Terminal**, then:
```powershell
az login
az account show --output table
az bicep install
```
✅ `az account show` shows your **student subscription**.

Then in the **Azure portal** (portal.azure.com): **Cost Management → Budgets → + Add**. Set a budget of €20 with email alerts at 50% and 90%.

---

## Step 11: Put the AI brief in the repo, commit and push to GitHub

1. Copy **`AI_ASSISTANT_BRIEF.md`** into `C:\dev\WidgetCo` and **rename it to `AGENTS.md`** (or whatever file name your AI assistant reads).
2. Copy this guide into the repo as `docs\SETUP.md` (create the `docs` folder).
3. In Visual Studio, open **View → Git Changes**.
4. **Check the file list:** `.env` and `local.settings.json` **must not appear**. If they do, stop and check Step 8.1.
5. Message: `M0: solution scaffolding, docker-compose, build settings` → **Commit All**.
6. Click **Push** (the ↑ arrow) → Visual Studio offers **Create a GitHub repository** → sign in to GitHub → set it to **Private** → **Create and Push**.

✅ Your code is on GitHub, without `.env` or `local.settings.json`.

---

## Done! What to do next

Give your AI assistant this exact message:

> *"Read AGENTS.md. Milestone M0 is done: the solution, projects, references, packages, Directory.Build.props and docker-compose.yml exist. Start M1 (Domain + Application + unit tests). Stop after M1 and explain what you built and why."*

After each milestone: **build → run the tests → read the explanation → commit**.

---

## If something goes wrong

| Problem | Fix |
|---|---|
| No ".NET 10.0" in the Framework list | Tools → Get Tools and Features → Modify → check that **.NET 10 SDK** is under *Individual components* |
| No ".NET 10.0 Isolated" in the Functions dialog | Tools → Options → search for **Azure Functions** → **Check for updates** → restart VS |
| Project landed in the wrong folder | Remove it from the solution, delete its folder in File Explorer, and add it again with the correct **Location** |
| `docker compose` doesn't work | Docker Desktop isn't running yet, or it's set to Windows containers (right-click the Docker icon → *Switch to Linux containers*) |
| SQL container stops right after starting | The password in `.env` is too weak; make it stronger and run `docker compose up -d` again |