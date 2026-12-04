using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Establishments;

/// <summary>
/// Base de test de l'isolation : schéma créé sous <c>healthy_migrator</c> (migration de test qui appelle <c>EnableEstablishmentRls</c>), accès sous
/// <c>healthy_app</c> avec l'intercepteur RLS, le contexte d'établissement étant positionné autour de la création de chaque <c>DbContext</c> (D3).
/// </summary>
public sealed class IsolationHarness
{
    private readonly EstablishmentContext _context = new();
    private readonly EstablishmentRlsConnectionInterceptor _interceptor;

    private IsolationHarness(string superuserConnectionString, string appConnectionString)
    {
        SuperuserConnectionString = superuserConnectionString;
        AppConnectionString = appConnectionString;
        _interceptor = new EstablishmentRlsConnectionInterceptor(_context);
    }

    /// <summary>Chaîne de connexion du superutilisateur du conteneur (contourne la RLS : sert à constater le filtre EF seul).</summary>
    public string SuperuserConnectionString { get; }

    /// <summary>Chaîne de connexion du rôle applicatif (soumis à la RLS).</summary>
    public string AppConnectionString { get; }

    /// <summary>Crée une base neuve, y applique la migration de test sous <c>healthy_migrator</c> et prépare l'accès sous <c>healthy_app</c>.</summary>
    public static async Task<IsolationHarness> CreateAsync(PostgreSqlFixture postgres, string name, string? appConnectionOverrides = null)
    {
        // Sans mise en commun, sauf demande explicite (test du pool) : chaque test crée sa base, et les connexions inactives de chaque pool
        // épuiseraient les 100 connexions du conteneur partagé avec les autres classes de test.
        var created = await postgres.CreateDatabaseAsync(name);
        var superuser = WithoutPooling(created);
        var app = PostgreSqlFixture.ToAppConnectionString(created);
        if (appConnectionOverrides is null)
            app = WithoutPooling(app);
        if (appConnectionOverrides is not null)
            app = new NpgsqlConnectionStringBuilder(app + ";" + appConnectionOverrides).ConnectionString;
        var harness = new IsolationHarness(superuser, app);

        await using (var migrator = new IsolationTestDbContext(
            new DbContextOptionsBuilder<IsolationTestDbContext>().UseNpgsql(WithoutPooling(PostgreSqlFixture.ToMigratorConnectionString(superuser))).Options,
            new EstablishmentContext()))
        {
            await migrator.Database.MigrateAsync();
        }

        return harness;
    }

    /// <summary>
    /// Exécute <paramref name="action"/> avec un <c>DbContext</c> créé <b>à l'intérieur</b> du contexte d'établissement donné, sous le rôle applicatif
    /// (RLS appliquée) avec le filtre EF.
    /// </summary>
    public Task<T> AsAppAsync<T>(Guid? establishmentId, Guid? patientId, Func<IsolationTestDbContext, Task<T>> action) =>
        RunAsync(AppConnectionString, establishmentId, patientId, action);

    /// <summary>Idem sous le superutilisateur : la RLS est contournée, seul le filtre EF limite les lignes.</summary>
    public Task<T> AsSuperuserAsync<T>(Guid? establishmentId, Guid? patientId, Func<IsolationTestDbContext, Task<T>> action) =>
        RunAsync(SuperuserConnectionString, establishmentId, patientId, action);

    /// <summary>Variante sans résultat de <see cref="AsAppAsync{T}"/>.</summary>
    public async Task AsAppAsync(Guid? establishmentId, Guid? patientId, Func<IsolationTestDbContext, Task> action) =>
        await AsAppAsync<int>(establishmentId, patientId, async db =>
        {
            await action(db);
            return 0;
        });

    /// <summary>Insère des lignes sous le rôle applicatif, chacune au titre de son propre établissement (la RLS l'exige).</summary>
    public async Task SeedAsync(params IsolationItem[] items)
    {
        foreach (var group in items.GroupBy(i => i.EstablishmentId))
        {
            await AsAppAsync(group.Key, null, async db =>
            {
                db.Items.AddRange(group);
                await db.SaveChangesAsync();
            });
        }
    }

    /// <summary>Crée une ligne de test.</summary>
    public static IsolationItem Item(Guid establishmentId, Guid patientId, string label) =>
        new() { EstablishmentId = establishmentId, PatientId = patientId, Label = label };

    /// <summary>Ouvre un <c>DbContext</c> sous le rôle applicatif, sans positionner de contexte (cas du traitement sans établissement).</summary>
    public IsolationTestDbContext CreateAppContext() => Create(AppConnectionString);

    private static string WithoutPooling(string connectionString) =>
        new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString;

    private async Task<T> RunAsync<T>(string connectionString, Guid? establishmentId, Guid? patientId, Func<IsolationTestDbContext, Task<T>> action)
    {
        using (_context.Use(establishmentId, patientId))
        {
            await using var db = Create(connectionString);
            return await action(db);
        }
    }

    private IsolationTestDbContext Create(string connectionString) =>
        new(
            new DbContextOptionsBuilder<IsolationTestDbContext>().UseNpgsql(connectionString).AddInterceptors(_interceptor).Options,
            _context);
}
