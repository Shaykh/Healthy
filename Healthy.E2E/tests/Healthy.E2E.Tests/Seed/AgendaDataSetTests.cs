using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests.Seed;

/// <summary>Cohérence du volet agenda du jeu de recette (D11), sans pile : chaque plage cible un acte et un praticien du jeu, aucune ne se chevauche.</summary>
public sealed class AgendaDataSetTests
{
    private static IEnumerable<(int Professional, int Establishment, string Label)> KnownActs() =>
        RecetteDataSet.Practices.Select(p => (p.ProfessionalIndex, p.EstablishmentIndex, p.ActLabel))
            .Concat(RecetteDataSet.ExtraActs.Select(a => (a.ProfessionalIndex, a.EstablishmentIndex, a.Label)));

    [Fact]
    public void Given_TheAgendaDataSet_When_ResolvingRuleActs_Then_EveryActBelongsToTheProfessionalInTheEstablishment()
    {
        var known = KnownActs().ToHashSet();
        foreach (var rule in RecetteDataSet.Rules)
            foreach (var label in rule.ActLabels)
                known.ShouldContain((rule.ProfessionalIndex, rule.EstablishmentIndex, label), $"rule of professional {rule.ProfessionalIndex} references an unknown act '{label}'");
    }

    [Fact]
    public void Given_TheAgendaDataSet_When_ComparingRulesOfOneProfessional_Then_NoTwoRulesOverlapAcrossEstablishments()
    {
        foreach (var group in RecetteDataSet.Rules.GroupBy(r => r.ProfessionalIndex))
        {
            var rules = group.ToList();
            for (var i = 0; i < rules.Count; i++)
                for (var j = i + 1; j < rules.Count; j++)
                {
                    if (rules[i].Weekday != rules[j].Weekday)
                        continue;
                    var overlaps = string.CompareOrdinal(rules[i].StartTime, rules[j].EndTime) < 0 && string.CompareOrdinal(rules[j].StartTime, rules[i].EndTime) < 0;
                    overlaps.ShouldBeFalse($"professional {group.Key}: {rules[i].StartTime}-{rules[i].EndTime} overlaps {rules[j].StartTime}-{rules[j].EndTime}");
                }
        }
    }

    [Fact]
    public void Given_TheAgendaDataSet_When_ReadingTheScenarios_Then_TheD11CasesArePresent()
    {
        // Praticien sur deux établissements, plages adjacentes : fin de l'une = début de l'autre.
        var adjacent = RecetteDataSet.Rules.Where(r => r.ProfessionalIndex == 3).ToList();
        adjacent.Select(r => r.EstablishmentIndex).Distinct().Count().ShouldBe(2);
        adjacent.Select(r => r.EndTime).ShouldContain(adjacent.Select(r => r.StartTime).First(t => adjacent.Any(r => r.EndTime == t)));

        // Praticien sans plage, plage non réservable en ligne, actes de 30 et de 45 minutes, comptes par rôle.
        RecetteDataSet.Rules.ShouldNotContain(r => r.ProfessionalIndex == RecetteDataSet.ProfessionalWithoutRulesIndex);
        RecetteDataSet.Rules.Where(r => r.ProfessionalIndex == RecetteDataSet.OfflineOnlyProfessionalIndex).ShouldAllBe(r => !r.OnlineBooking);
        RecetteDataSet.ExtraActs.ShouldContain(a => a.DurationMinutes == 45);
        RecetteDataSet.StaffAccounts.Select(a => a.Role).Order().ShouldBe(["establishment_admin", "reception", "replacement", "secretary"]);
        RecetteDataSet.StaffAccounts.Select(a => a.Email).Distinct().Count().ShouldBe(4);
    }
}
