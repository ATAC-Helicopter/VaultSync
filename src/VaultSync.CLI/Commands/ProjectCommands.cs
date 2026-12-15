using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Spectre.Console;
using Spectre.Console.Cli;
using VaultSync.Core.Models;
using VaultSync.Core.Repositories;
using VaultSync.Core.Config;
using VaultSync.Core.Services;
using VaultSync.CLI.Config;

namespace VaultSync.CLI.Commands
{
    sealed class AddProjectSettings : CommandSettings
    {
        [CommandArgument(0, "<name>")] public string Name { get; init; } = "";
        [CommandArgument(1, "<path>")] public string PathArg { get; init; } = "";
        [CommandOption("--preset")] public string Preset { get; init; } = "custom";
        [CommandOption("--db")] public string? Db { get; init; }
        [CommandOption("--quiet")] public bool Quiet { get; init; } = false;
    }

    sealed class AddProjectCommand : AsyncCommand<AddProjectSettings>
    {
        public override Task<int> ExecuteAsync(CommandContext context, AddProjectSettings s, CancellationToken cancellationToken)
        {
            string db = ConfigHelper.ResolveDb(s.Db);
            var repo = new SqliteRepository(db);
            repo.EnsureSchema();

            string fullPath = Path.GetFullPath(ConfigHelper.ExpandUserPath(s.PathArg));
            if (!Directory.Exists(fullPath))
                throw new DirectoryNotFoundException(fullPath);

            if (repo.GetProjectByName(s.Name) is not null)
                throw new InvalidOperationException($"Project '{s.Name}' already exists");

            SourceAvailabilityService.ValidateTarget(repo, ConfigHelper.Load(), 0, fullPath);
            int id = repo.RegisterProject(new Project { Name = s.Name, RootPath = fullPath, Preset = s.Preset });

            if (!s.Quiet)
                AnsiConsole.MarkupLine($"[green]Added[/] project [bold]{Markup.Escape(s.Name)}[/] (id {id}) -> {Markup.Escape(fullPath)} [grey](preset: {Markup.Escape(s.Preset)})[/]");

            return Task.FromResult(0);
        }
    }

    sealed class RemoveProjectSettings : CommandSettings
    {
        [CommandArgument(0, "<name>")] public string Name { get; init; } = "";
        [CommandOption("--db")] public string? Db { get; init; }
        [CommandOption("--yes")] public bool Yes { get; init; } = false;
        [CommandOption("--quiet")] public bool Quiet { get; init; } = false;
    }

    sealed class RemoveProjectCommand : AsyncCommand<RemoveProjectSettings>
    {
        public override Task<int> ExecuteAsync(CommandContext context, RemoveProjectSettings s, CancellationToken cancellationToken)
        {
            if (!s.Yes && (s.Quiet || Console.IsInputRedirected))
            {
                Console.Error.WriteLine("Project removal requires --yes when --quiet is set or standard input is redirected.");
                return Task.FromResult(2);
            }

            string db = ConfigHelper.ResolveDb(s.Db);
            var repo = new SqliteRepository(db);
            repo.EnsureSchema();

            var existing = repo.GetProjectByName(s.Name);
            if (existing is null)
                throw new InvalidOperationException($"Project '{s.Name}' not found");

            if (!s.Yes)
            {
                AnsiConsole.MarkupLine(
                    "[yellow]This removes the project registration and local history index only.[/] " +
                    "Source files and stored backup files remain.");
                bool confirm = AnsiConsole.Confirm($"Unregister project [bold]{Markup.Escape(s.Name)}[/]?");
                if (!confirm) { AnsiConsole.MarkupLine("[yellow]Aborted[/]"); return Task.FromResult(1); }
            }

            DeleteStats stats = repo.DeleteProjectCascade(existing.Id);
            if (stats.Projects == 0)
                throw new InvalidOperationException($"Project '{s.Name}' not found (nothing deleted)");

            if (!s.Quiet)
                AnsiConsole.MarkupLine(
                    $"[green]Unregistered[/] project [bold]{Markup.Escape(s.Name)}[/] - " +
                    $"Local snapshots indexed: {stats.Snapshots}, indexed files: {stats.Files}. " +
                    "Source files and stored backup files were not deleted.");

            return Task.FromResult(0);
        }
    }

    sealed class SetPathSettings : CommandSettings
    {
        [CommandArgument(0, "<name>")] public string Name { get; init; } = "";
        [CommandArgument(1, "<newPath>")] public string NewPath { get; init; } = "";
        [CommandOption("--db")] public string? Db { get; init; }
        [CommandOption("--quiet")] public bool Quiet { get; init; } = false;
    }

    sealed class SetPathCommand : AsyncCommand<SetPathSettings>
    {
        public override Task<int> ExecuteAsync(CommandContext context, SetPathSettings s, CancellationToken cancellationToken)
        {
            string db = ConfigHelper.ResolveDb(s.Db);
            var repo = new SqliteRepository(db);
            repo.EnsureSchema();

            string full = Path.GetFullPath(ConfigHelper.ExpandUserPath(s.NewPath));
            if (!Directory.Exists(full)) throw new DirectoryNotFoundException(full);

            var project = repo.GetProjectByName(s.Name) ?? throw new InvalidOperationException("Unknown project.");
            string oldPath = project.RootPath;
            SourceAvailabilityService.Relocate(repo, ConfigHelper.Load(), project, full);

            if (!s.Quiet)
                AnsiConsole.MarkupLine($"[green]Updated[/] [bold]{Markup.Escape(s.Name)}[/] path: {Markup.Escape(oldPath ?? "?")} -> {Markup.Escape(full)}");

            return Task.FromResult(0);
        }
    }

    sealed class ListProjectsSettings : CommandSettings
    {
        [CommandOption("--db")] public string? Db { get; init; }
        [CommandOption("--json")] public bool Json { get; init; } = false;
    }

    sealed class ListProjectsCommand : AsyncCommand<ListProjectsSettings>
    {
        public override Task<int> ExecuteAsync(CommandContext context, ListProjectsSettings s, CancellationToken cancellationToken)
        {
            string db = ConfigHelper.ResolveDb(s.Db);
            var repo = new SqliteRepository(db);
            repo.EnsureSchema();

            IEnumerable<Project> rows = repo.ListProjects();
            if (s.Json)
            {
                Console.WriteLine(JsonSerializer.Serialize(rows.Select(r => new
                {
                    r.Id, r.ExternalId, r.Name, r.RootPath, r.Preset, CreatedUtc = r.CreatedUtc.ToString("u")
                }), CommandJsonOptions.Indented));
                return Task.FromResult(0);
            }

            Table table = new Table().Border(TableBorder.Rounded);
            table.AddColumn("Name");
            table.AddColumn(new TableColumn("Path").NoWrap());
            table.AddColumn("Preset");
            table.AddColumn("Created (UTC)");

            foreach (Project p in rows) table.AddRow(p.Name, p.RootPath, p.Preset, p.CreatedUtc.ToString("u"));
            AnsiConsole.Write(table);
            return Task.FromResult(0);
        }
    }

    sealed class DiscoverProjectsSettings : CommandSettings
    {
        [CommandOption("--root-id")] public string? RootId { get; init; }
        [CommandOption("--root")] public string? OverrideRoot { get; init; }
        [CommandOption("--json")] public bool Json { get; init; } = false;
    }

    sealed class DiscoverProjectsCommand : AsyncCommand<DiscoverProjectsSettings>
    {
        public override async Task<int> ExecuteAsync(CommandContext context, DiscoverProjectsSettings s, CancellationToken cancellationToken)
        {
            AppConfig config = ConfigHelper.Load();

            if (s.RootId is not null)
            {
                if (s.OverrideRoot is not null) throw new ArgumentException("Choose either --root or --root-id.");
                var selected = config.GetProjectRoots().SingleOrDefault(r => r.Id == s.RootId && r.Enabled)
                    ?? throw new ArgumentException("Unknown or disabled root ID.");
                config = new AppConfig { ProjectRoots = [selected] };
            }
            if (!string.IsNullOrWhiteSpace(s.OverrideRoot))
            {
                config = new AppConfig { ProjectsRoot = s.OverrideRoot };
            }

            var discovery = new ProjectDiscoveryService();
            var scan = await discovery.ScanAsync(config, cancellationToken);
            var projects = scan.Projects;
            int exit = 0;
            foreach (var root in scan.Roots.Where(r => r.State != RootScanState.Available))
            {
                Console.Error.WriteLine($"{root.RootId}: {root.State} {root.Error}");
                exit = 2;
            }

            if (s.Json)
            {
                Console.WriteLine(JsonSerializer.Serialize(projects, CommandJsonOptions.Indented));
                return exit;
            }

            if (projects.Count == 0)
            {
                AnsiConsole.MarkupLine("[yellow]No projects found.[/] Check your Projects Root in settings or use --root to override.");
                return exit;
            }

            Table table = new Table().Border(TableBorder.Rounded);
            table.AddColumn("Name");
            table.AddColumn(new TableColumn("Path").NoWrap());
            table.AddColumn("Last snapshot");
            table.AddColumn("Last size");

            foreach (DiscoveredProject p in projects)
            {
                string lastSnapshot = p.LastSnapshotTime?.ToString("u") ?? "-";
                string size = p.LastSnapshotSizeBytes.HasValue
                    ? ByteSizeFormat.FormatBytes(p.LastSnapshotSizeBytes.Value, "0.#")
                    : "-";
                table.AddRow(Markup.Escape(p.Name), Markup.Escape(p.Path), lastSnapshot, size);
            }

            AnsiConsole.Write(table);
            return exit;
        }
    }
}
