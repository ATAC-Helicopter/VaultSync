using Spectre.Console.Cli;
using System.Text.Json;
using VaultSync.CLI.Config;
using VaultSync.Core.Config;
using VaultSync.Core.Repositories;
using VaultSync.Core.Services;

namespace VaultSync.CLI.Commands;

sealed class RootSettings : CommandSettings
{
    [CommandArgument(0, "<action>")] public string Action { get; init; } = "";
    [CommandArgument(1, "[path-or-id]")] public string? Value { get; init; }
    [CommandOption("--name")] public string? Name { get; init; }
    [CommandOption("--path")] public string? PathArg { get; init; }
    [CommandOption("--json")] public bool Json { get; init; }
    [CommandOption("--order")] public int? Order { get; init; }
}

sealed class RootCommand : AsyncCommand<RootSettings>
{
    public override async Task<int> ExecuteAsync(CommandContext context, RootSettings s, CancellationToken ct)
    {
        var config = ConfigHelper.Load();
        var roots = config.GetProjectRoots().ToList();
        if (s.Action == "check")
        {
            var scan = await new ProjectDiscoveryService().ScanAsync(config, ct);
            if (s.Json)
                Console.WriteLine(JsonSerializer.Serialize(scan.Roots.Select(r => new { r.RootId, State = r.State.ToString(), r.Error }), CommandJsonOptions.Indented));
            else
                foreach (var r in scan.Roots) Console.WriteLine($"{r.RootId}\t{r.State}\t{r.Error}");
            return scan.Roots.All(r => r.State == RootScanState.Available) ? 0 : 2;
        }
        if (s.Action == "list")
        {
            if (s.Json) Console.WriteLine(JsonSerializer.Serialize(roots, CommandJsonOptions.Indented));
            else foreach (var r in roots)
                Console.WriteLine($"{r.Id}\t{r.Name}\t{r.Path}\t{(r.Enabled ? "enabled" : "disabled")}{(r.IsDefault ? " *" : "")}");
            return 0;
        }
        if (string.IsNullOrWhiteSpace(s.Value)) throw new ArgumentException("Supply a root ID or a path for add.");
        if (s.Action == "add")
        {
            string path = ConfigHelper.ExpandUserPath(s.Value);
            roots.Add(new ProjectRootConfig { Name = s.Name ?? new DirectoryInfo(path).Name,
                Path = path, SortOrder = roots.Count, IsDefault = roots.Count == 0 });
        }
        else
        {
            int index = roots.FindIndex(r => r.Id == s.Value);
            if (index < 0) throw new ArgumentException("Unknown project root ID.");
            var root = roots[index];
            switch (s.Action)
            {
                case "update":
                    roots.RemoveAt(index);
                    roots.Insert(s.Order ?? index, root with { Name = s.Name ?? root.Name,
                        Path = s.PathArg is null ? root.Path : ConfigHelper.ExpandUserPath(s.PathArg) });
                    break;
                case "enable": roots[index] = root with { Enabled = true }; break;
                case "disable": roots[index] = root with { Enabled = false, IsDefault = false }; break;
                case "remove": roots.RemoveAt(index); break;
                case "set-default":
                    roots = roots.Select(r => r with { IsDefault = r.Id == root.Id }).ToList();
                    break;
                default: throw new ArgumentException("Use list, check, add, update, enable, disable, set-default or remove.");
            }
        }
        await AppConfigStore.UpdateProjectRootsAsync(roots.Select((r,i) => r with { SortOrder = i }), config.ProjectRootsRevision, ct);
        return 0;
    }
}

sealed class RelocateSettings : CommandSettings
{
    [CommandOption("--project-id")] public int ProjectId { get; init; }
    [CommandOption("--path")] public string PathArg { get; init; } = "";
    [CommandOption("--db")] public string? Db { get; init; }
    [CommandOption("--yes")] public bool Yes { get; init; }
}

sealed class RelocateCommand : AsyncCommand<RelocateSettings>
{
    public override Task<int> ExecuteAsync(CommandContext context, RelocateSettings s, CancellationToken ct)
    {
        var repo = new SqliteRepository(ConfigHelper.ResolveDb(s.Db));
        repo.EnsureSchema();
        var project = repo.GetProjectById(s.ProjectId) ?? throw new ArgumentException("Unknown project ID.");
        var target = ConfigHelper.ExpandUserPath(s.PathArg);
        var config = ConfigHelper.Load();
        SourceAvailabilityService.ValidateTarget(repo, config, project.Id, target);
        Console.WriteLine($"{project.Id} {project.Name}: {project.RootPath} -> {target}");
        if (!s.Yes)
        {
            Console.WriteLine("Preview only. Use --yes to change the registration. No files will be moved.");
            return Task.FromResult(0);
        }
        ct.ThrowIfCancellationRequested();
        SourceAvailabilityService.Relocate(repo, config, project, target);
        return Task.FromResult(0);
    }
}
