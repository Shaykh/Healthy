using System.Diagnostics;

namespace Healthy.E2E.Tests;

/// <summary>
/// Pilote la pile Docker Compose « full » (<c>docker-compose.yml</c> + <c>docker-compose.full.yml</c>) pour les scénarios de
/// résilience : arrêt ou pause d'un backend. Le dépôt est localisé en remontant depuis le dossier de sortie des tests ;
/// <c>E2E__ComposeProject</c> impose le nom du projet Compose si la pile n'a pas celui du dossier.
/// </summary>
public static class ComposeRunner
{
    private static readonly string[] ComposeFiles = ["docker-compose.yml", "docker-compose.full.yml"];

    /// <summary>Exécute <c>docker compose &lt;arguments&gt;</c> et lève une exception si la commande échoue.</summary>
    public static async Task RunAsync(params string[] arguments)
    {
        var root = FindRepositoryRoot();
        var startInfo = new ProcessStartInfo("docker")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("compose");
        var project = Environment.GetEnvironmentVariable("E2E__ComposeProject");
        if (!string.IsNullOrWhiteSpace(project))
        {
            startInfo.ArgumentList.Add("-p");
            startInfo.ArgumentList.Add(project);
        }

        foreach (var file in ComposeFiles)
        {
            startInfo.ArgumentList.Add("-f");
            startInfo.ArgumentList.Add(file);
        }

        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start the 'docker' process.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0)
            throw new InvalidOperationException(
                $"'docker compose {string.Join(' ', arguments)}' failed (exit {process.ExitCode}): {await stderr} {await stdout}");
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, ComposeFiles[1])))
                return directory.FullName;
            directory = directory.Parent;
        }

        throw new InvalidOperationException($"Could not find '{ComposeFiles[1]}' above '{AppContext.BaseDirectory}'.");
    }
}
