using System.Text.RegularExpressions;
using Shouldly;

namespace Healthy.Appointment.ArchitectureTests;

/// <summary>
/// REV-16-012 (D6) : la portée « patient » ouvre la RLS des rendez-vous et de la liste d'attente à un patient et à ses personnes à charge. Les seuls types qui la posent par
/// <c>IEstablishmentContextAccessor.Use(établissement, patient)</c> sont figés ici ; tout nouvel usage impose de l'ajouter et de le justifier dans la note de réalisation.
/// L'analyse porte sur les sources : la compilation ne distingue pas un <c>patientId</c> fourni de sa valeur par défaut.
/// </summary>
public sealed class PatientContextArchitectureTests
{
    private static readonly Regex UseCall = new(@"\.Use\(", RegexOptions.Compiled);

    private static DirectoryInfo SourceRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Healthy.Appointment.slnx")))
            directory = directory.Parent;

        directory.ShouldNotBeNull("The service root (Healthy.Appointment.slnx) must be found above the test binaries.");
        return new DirectoryInfo(Path.Combine(directory.FullName, "src"));
    }

    /// <summary>Un appel <c>Use(…)</c> porte un second argument : une virgule au premier niveau de parenthèses.</summary>
    private static bool HasSecondArgument(string source, int start)
    {
        var depth = 1;
        for (var i = start; i < source.Length && depth > 0; i++)
        {
            if (source[i] is '(' or '{' or '[')
                depth++;
            else if (source[i] is ')' or '}' or ']')
                depth--;
            else if (source[i] == ',' && depth == 1)
                return true;
        }

        return false;
    }

    [Fact]
    public void Given_TheSources_When_LookingForPatientContexts_Then_OnlyTheNamedTypesPoseOne()
    {
        var users = SourceRoot().EnumerateFiles("*.cs", SearchOption.AllDirectories)
            .Where(file => !file.FullName.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(file =>
            {
                var source = File.ReadAllText(file.FullName);
                return UseCall.Matches(source).Any(match => HasSecondArgument(source, match.Index + match.Length));
            })
            .Select(file => Path.GetFileNameWithoutExtension(file.Name))
            .Order(StringComparer.Ordinal)
            .ToList();

        users.ShouldBe(["BookAppointmentCommandHandler", "CancelAppointmentCommandHandler", "RescheduleAppointmentCommandHandler"]);
    }
}
