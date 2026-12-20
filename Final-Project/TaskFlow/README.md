# TaskFlow
### Project & Task Management System

**Work Smarter. Stay Organized. Achieve More.**

TaskFlow is a web application for teams. Users create projects, break them into tasks, assign the tasks to
team members and follow every task's status on a drag-and-drop Kanban board (To Do / In Progress / Completed).
A dashboard gives a quick overview of projects, open and overdue tasks and who is working on what.

It is a single **ASP.NET Core MVC** application (controllers + Razor views). There is no separate REST API:
controllers call the application services / `DbContext` directly. The only AJAX call is the small POST sent by
the Kanban board when a card is dropped (`TasksController.UpdateStatus`).

## Features

| Area | What you can do |
|---|---|
| **Authentication** | Register, log in and log out (cookie authentication). Every page except Login/Register requires a signed-in user; the signed-in user is shown in the sidebar and account menu. |
| **Dashboard** | Project and member counters, open / overdue / completed tasks, "overdue" and "due in the next 3 days" lists, recent projects, tasks-by-status and tasks-by-priority charts. |
| **Projects** | Create, edit, delete, details page with progress, task list and project team (add / remove members, Admin or Member role). Project status (Planned, Active, Completed, Overdue) is derived from its dates and tasks. |
| **Tasks** | Create, edit, delete, filter by status / priority / project / assignee and free-text search. Business rules: due date cannot be in the past, new tasks start in To Do. |
| **Kanban board** | Three columns. Drag a card to the next column to update its status; optional per-project view and quick filters (all / mine / high priority). |
| **Team members** | Create, edit, delete, search, details page with assigned tasks and projects. A team member is an application user (with a login password). |

Kanban rule (enforced by `TaskService.ChangeStatusAsync`): a task can only move **forward one step at a time**
(To Do -> In Progress -> Completed). Anything else is rejected by the server and the card jumps back with an error message.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- SQL Server (LocalDB, SQL Server Express or a full instance)
- The Entity Framework Core command-line tool:

  ```bash
  dotnet tool install -g dotnet-ef
  ```

## Configuration

The connection string lives in `TaskFlow/appsettings.json` (`ConnectionStrings:DefaultConnection`). It points to
SQL Server LocalDB by default:

```json
"DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=TaskFlowDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
```

If you use another SQL Server instance (or SQL authentication), **do not edit and commit real credentials**.
Copy the example file and put your values in the git-ignored local override:

```bash
cd TaskFlow
cp appsettings.example.json appsettings.Development.json   # then edit the connection string
```

`appsettings.Development.json` is listed in `.gitignore` and overrides `appsettings.json` when running in Development.

## Create the database

From the repository root:

```bash
dotnet ef database update --project TaskFlow
```

This applies the two existing migrations and creates the tables.

## Run

```bash
dotnet run --project TaskFlow --launch-profile https
```

Then open <https://localhost:7169> (or <http://localhost:5255> with `--launch-profile http`).

In the **Development** environment the app seeds sample data on first start (4 team members, 3 projects,
10 tasks in different states, some overdue). Nothing is seeded in other environments.

### Default login (Development seed data)

| Email | Password |
|---|---|
| `ahmed@taskflow.com` | `Password123!` |

The other seeded users (`ezzab@`, `soheila@`, `ragda@taskflow.com`) use the same password. You can also create your own
account on the **Register** page. The seeded password is for local development only.

## Tests

```bash
dotnet build
dotnet test
```

The test project covers the services (status transitions, due-date rule, filtering, dashboard counts), authentication
(password hashing, login/register/logout, open-redirect protection, `[Authorize]` coverage), the MVC controllers
(including the Kanban `UpdateStatus` action) and the seeder. Tests use the EF Core in-memory provider, so no SQL Server is needed.

## Project structure

```
TaskFlow/                 ASP.NET Core MVC application
  Controllers/            Home (dashboard), Account, Projects, Tasks (incl. Board), TeamMembers
  Services/               Business logic used directly by the controllers
  ViewModels/             Models passed to the Razor views
  Models/, Data/          EF Core entities, AppDbContext, migrations, development seeder
  Views/                  Razor views and shared layouts
  wwwroot/                CSS, JavaScript (site.js, board.js, dashboard.js) and client libraries
TaskFlow.Tests/           xUnit tests
```

## Notes

- Security: passwords are hashed with ASP.NET Core's `PasswordHasher` (PBKDF2); all POST forms use anti-forgery tokens,
  including the Kanban AJAX request (token sent in the `RequestVerificationToken` header).
- Bootstrap, jQuery and Chart.js are served from `wwwroot/lib`. Bootstrap Icons are loaded from the jsDelivr CDN.
- Every signed-in user can manage all projects, tasks and members (there are no per-project permissions yet).

## Technologies

C#, ASP.NET Core MVC (.NET 10), Razor, Entity Framework Core, Microsoft SQL Server, Bootstrap 5, Chart.js, xUnit.


## v2: what to run and which keys to fill

Run from the repository root. Install the EF tool once: `dotnet tool install -g dotnet-ef`.

```bash
dotnet build TaskFlow.slnx
dotnet test TaskFlow.slnx
dotnet ef database update --project TaskFlow
dotnet run --project TaskFlow
```

The new migration is `20261201050000_AddTaskAttachmentsAndAttendance` (tables TaskAttachments, AttendanceSessions, AttendanceRecords).
To see the SQL first: `dotnet ef migrations script 20261130191114_ddnvites 20261201050000_AddTaskAttachmentsAndAttendance --project TaskFlow`.
To check the model matches the migrations: `dotnet ef migrations has-pending-model-changes --project TaskFlow`.

Put these keys in `TaskFlow/appsettings.Development.json` (git-ignored, never commit real values):

```json
{
  "ConnectionStrings": { "DefaultConnection": "..." },
  "Seed": { "AdminPassword": "choose-a-password" },
  "Smtp": { "Host": "", "Port": "587", "User": "", "Password": "", "From": "" }
}
```

- `Seed:AdminPassword`: on every start in Development, ALL users and their data are deleted and one Leader is created: mahamed22440@gmail.com, already activated. If the key is empty nothing is deleted.
- `Smtp:*`: if `Smtp:Host` is empty in Development, emails (codes, invites) are written to the console log instead.
- Uploads go to `TaskFlow/wwwroot/uploads/` (git-ignored). Arabic is the default language; the AR/EN switch is in the top bar.
