using System.Text;
using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using NpgsqlTypes;

namespace Healthy.Directory.Infrastructure.Persistence;

/// <summary>
/// Lecture publique de l'annuaire dans <c>search_entries</c> (D3, D5, D6). La recherche est <b>une requête par page</b> : filtres combinables (RG-024), géographie par
/// distance PostGIS (RG-022), texte sans accents (vecteur français, puis similarité de trigrammes pour une faute légère, RG-023), regroupement par praticien ou établissement
/// (le site retenu suit les critères du tri : le plus proche pour <c>distance</c> et <c>fee</c> avec une position, sinon celui de la prochaine disponibilité la plus proche),
/// tri (RG-021) et pagination (RG-027). Le SQL est assemblé à partir de fragments constants : toutes les valeurs
/// passent par des paramètres. Seuil de similarité : <c>Directory:Search:SimilarityThreshold</c> (0,5 par défaut).
/// </summary>
internal sealed class DirectorySearchReader(DirectoryDbContext context, IConfiguration configuration) : IDirectorySearchReader
{
    private const double DefaultSimilarityThreshold = 0.5;

    public async Task<DirectorySearchPage> SearchAsync(DirectorySearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        var threshold = configuration.GetValue("Directory:Search:SimilarityThreshold", DefaultSimilarityThreshold);
        var parameters = new List<NpgsqlParameter>();
        var conditions = new List<string> { "s.\"Published\"" };
        var hasPosition = criteria.Latitude.HasValue && criteria.Longitude.HasValue;
        string distance = "NULL::double precision";

        if (hasPosition)
        {
            parameters.Add(new NpgsqlParameter("lat", NpgsqlDbType.Double) { Value = criteria.Latitude });
            parameters.Add(new NpgsqlParameter("lon", NpgsqlDbType.Double) { Value = criteria.Longitude });
            parameters.Add(new NpgsqlParameter("radius", NpgsqlDbType.Double) { Value = criteria.RadiusMeters ?? 5000d });
            const string point = "ST_SetSRID(ST_MakePoint(@lon, @lat), 4326)::geography";
            distance = $"ST_Distance(s.\"Location\", {point})";
            conditions.Add($"s.\"Location\" IS NOT NULL AND ST_DWithin(s.\"Location\", {point}, @radius)");
        }

        if (criteria.Text is { } text)
        {
            parameters.Add(new NpgsqlParameter("q", NpgsqlDbType.Text) { Value = text });
            parameters.Add(new NpgsqlParameter("threshold", NpgsqlDbType.Double) { Value = threshold });
            conditions.Add(
                "(s.\"SearchVector\" @@ plainto_tsquery('french', @q) OR similarity(s.\"NameNormalized\", @q) >= @threshold OR word_similarity(@q, s.\"SearchText\") >= @threshold)");
        }

        if (criteria.Specialty is not null)
        {
            parameters.Add(new NpgsqlParameter("specialty", NpgsqlDbType.Text) { Value = criteria.Specialty });
            conditions.Add("@specialty = ANY(s.\"SpecialtyCodes\")");
        }

        if (criteria.Commune is not null)
        {
            parameters.Add(new NpgsqlParameter("commune", NpgsqlDbType.Text) { Value = criteria.Commune });
            conditions.Add("s.\"CommuneCode\" = @commune");
        }

        if (criteria.Neighbourhood is not null)
        {
            parameters.Add(new NpgsqlParameter("neighbourhood", NpgsqlDbType.Text) { Value = criteria.Neighbourhood });
            conditions.Add("s.\"NeighbourhoodCode\" = @neighbourhood");
        }

        if (criteria.Mode is not null)
        {
            parameters.Add(new NpgsqlParameter("mode", NpgsqlDbType.Text) { Value = criteria.Mode });
            conditions.Add("@mode = ANY(s.\"Modes\")");
        }

        if (criteria.Gender is not null)
        {
            parameters.Add(new NpgsqlParameter("gender", NpgsqlDbType.Text) { Value = criteria.Gender });
            conditions.Add("(s.\"Kind\" = 'establishment' OR s.\"Gender\" = @gender)");
        }

        if (criteria.MaxFeeXof is { } maxFee)
        {
            parameters.Add(new NpgsqlParameter("maxfee", NpgsqlDbType.Integer) { Value = maxFee });
            conditions.Add("s.\"FeeMinXof\" <= @maxfee");
        }

        if (criteria.AcceptsCmu)
            conditions.Add("s.\"AcceptsCmu\"");

        if (criteria.AvailableBefore is { } before)
        {
            parameters.Add(new NpgsqlParameter("before", NpgsqlDbType.TimestampTz) { Value = DateTime.SpecifyKind(before.ToUniversalTime(), DateTimeKind.Utc) });
            conditions.Add("s.\"NextAvailableAt\" < @before");
        }

        // Le tri est choisi parmi des fragments constants (jamais construit à partir de la saisie).
        var order = criteria.Sort switch
        {
            "distance" => "\"DistanceMeters\" NULLS LAST, \"NameNormalized\", \"TargetId\"",
            "fee" => "\"FeeMinXof\" NULLS LAST, \"DistanceMeters\" NULLS LAST, \"NameNormalized\", \"TargetId\"",
            _ => "\"NextAvailableAt\" NULLS LAST, \"DistanceMeters\" NULLS LAST, \"NameNormalized\", \"TargetId\""
        };

        // Site qui représente une entrée à plusieurs sites (après les filtres) : par distance (tris « distance » et « fee » avec une position), la disponibilité départageant les
        // égalités ; sinon par disponibilité (sans disponibilité en dernier) puis distance, nulle sans position. Nom et identifiant du site rendent le choix stable.
        var pickOrder = hasPosition && criteria.Sort is "distance" or "fee"
            ? "\"DistanceMeters\" NULLS LAST, \"NextAvailableAt\" NULLS LAST"
            : "\"NextAvailableAt\" NULLS LAST, \"DistanceMeters\" NULLS LAST";

        var sql = new StringBuilder()
            .Append("WITH filtered AS (SELECT s.*, ").Append(distance).Append(" AS \"DistanceMeters\" FROM \"SearchEntries\" s WHERE ").Append(string.Join(" AND ", conditions)).Append("), ")
            .Append("picked AS (SELECT DISTINCT ON (\"Kind\", \"TargetId\") * FROM filtered ORDER BY \"Kind\", \"TargetId\", ").Append(pickOrder).Append(", \"SiteName\", \"SiteId\") ")
            .Append("SELECT \"Kind\", \"TargetId\", \"SiteId\", \"DisplayName\", \"SpecialtyCodes\", \"CommuneCode\", \"NeighbourhoodCode\", \"Landmark\", \"DistanceMeters\", \"FeeMinXof\", ")
            .Append("\"AcceptsCmu\", \"Modes\", \"Verified\", \"NextAvailableAt\", \"Latitude\", \"Longitude\", count(*) OVER() AS \"Total\" FROM picked ORDER BY ").Append(order)
            .Append(" OFFSET @skip LIMIT @take").ToString();

        parameters.Add(new NpgsqlParameter("skip", NpgsqlDbType.Integer) { Value = criteria.Skip });
        parameters.Add(new NpgsqlParameter("take", NpgsqlDbType.Integer) { Value = criteria.Take });

        var rows = await context.Database.SqlQueryRaw<SearchRow>(sql, parameters.Cast<object>().ToArray()).AsNoTracking().ToListAsync(cancellationToken);
        var total = rows.Count > 0 ? (int)rows[0].Total : 0;
        if (rows.Count == 0 && criteria.Skip > 0)
        {
            // Page au-delà du dernier résultat : le total se lit sur la première page.
            var first = await SearchAsync(criteria with { Skip = 0, Take = 1 }, cancellationToken);
            total = first.TotalCount;
        }

        return new DirectorySearchPage(
            rows.Select(r => new DirectorySearchRow(
                r.Kind, r.TargetId, r.SiteId, r.DisplayName, r.SpecialtyCodes, r.CommuneCode, r.NeighbourhoodCode, r.Landmark, r.DistanceMeters, r.FeeMinXof, r.AcceptsCmu,
                r.Modes, r.Verified, r.NextAvailableAt, r.Latitude, r.Longitude)).ToList(),
            total);
    }

    public async Task<ProfessionalPublicData?> GetProfessionalAsync(Guid professionalId, CancellationToken cancellationToken = default)
    {
        var entries = await context.SearchEntries.AsNoTracking()
            .Where(e => e.Kind == SearchKinds.Professional && e.TargetId == professionalId)
            .OrderBy(e => e.EstablishmentName).ThenBy(e => e.SiteName).ThenBy(e => e.SiteId)
            .ToListAsync(cancellationToken);
        if (entries.Count == 0)
            return null;

        var profile = await context.PractitionerProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.ProfessionalId == professionalId, cancellationToken);
        if (profile is null)
            return null;

        var establishmentIds = entries.Select(e => e.EstablishmentId).Distinct().ToList();
        var acts = await context.PublicActs.AsNoTracking()
            .Where(a => a.ProfessionalId == professionalId && !a.Deleted && establishmentIds.Contains(a.EstablishmentId))
            .ToListAsync(cancellationToken);
        return new ProfessionalPublicData(profile, entries, acts);
    }

    public async Task<EstablishmentPublicData?> GetEstablishmentAsync(Guid establishmentId, CancellationToken cancellationToken = default)
    {
        var entries = await context.SearchEntries.AsNoTracking()
            .Where(e => e.Kind == SearchKinds.Establishment && e.TargetId == establishmentId)
            .OrderBy(e => e.SiteName).ThenBy(e => e.SiteId)
            .ToListAsync(cancellationToken);
        if (entries.Count == 0)
            return null;

        var practitioners = await context.SearchEntries.AsNoTracking()
            .Where(e => e.Kind == SearchKinds.Professional && e.EstablishmentId == establishmentId)
            .ToListAsync(cancellationToken);
        return new EstablishmentPublicData(entries, practitioners);
    }

    /// <summary>Colonnes de la requête de recherche (type sans clé, lu par <c>SqlQueryRaw</c>).</summary>
    private sealed class SearchRow
    {
        public string Kind { get; set; } = string.Empty;
        public Guid TargetId { get; set; }
        public Guid SiteId { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public string[] SpecialtyCodes { get; set; } = [];
        public string CommuneCode { get; set; } = string.Empty;
        public string? NeighbourhoodCode { get; set; }
        public string? Landmark { get; set; }
        public double? DistanceMeters { get; set; }
        public int? FeeMinXof { get; set; }
        public bool AcceptsCmu { get; set; }
        public string[] Modes { get; set; } = [];
        public bool Verified { get; set; }
        public DateTime? NextAvailableAt { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public long Total { get; set; }
    }
}
