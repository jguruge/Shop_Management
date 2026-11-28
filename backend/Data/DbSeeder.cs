using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Auth.Services;
using ShopManagement.Api.Features.Catalog.Services;

namespace ShopManagement.Api.Data;

// Development seed data: admin account, supplier and a few demo products.
public class DbSeeder(AppDbContext db, PasswordHasher passwordHasher, IConfiguration configuration)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        await SeedAdminAsync(ct);
        await SeedReferenceCatalogAsync(ct);
        await SeedSuppliersAsync(ct);
        await SeedFilterCatalogAsync(ct);
        await ProductCatalogSync.SyncOilFiltersAsync(db, ct);
    }

    // Filter price lists shipped with the app (Data/Seed/*.json); each source is loaded once
    private async Task SeedFilterCatalogAsync(CancellationToken ct)
    {
        var assembly = typeof(DbSeeder).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith("Seed.") && n.EndsWith(".json") && n.Contains("-filters-")))
        {
            await using var stream = assembly.GetManifestResourceStream(name)!;
            var list = await JsonSerializer.DeserializeAsync<FilterPriceList>(stream, JsonOptions, ct);
            var marker = $"seed:{list?.Source}";
            if (list is null || await db.PriceListImports.AnyAsync(i => i.FileHash == marker, ct)) continue;

            // A newer edition updates the filters already known (products stay linked) and adds the new ones
            var existing = await db.FilterCatalog.Where(f => f.Brand == list.Brand).ToDictionaryAsync(f => (f.Kind, f.PartNo, f.MakeGroup), ct);
            foreach (var i in list.Items.DistinctBy(i => (i.Kind, i.PartNo, i.Make)))
            {
                if (!existing.TryGetValue((i.Kind, i.PartNo, i.Make), out var item))
                {
                    item = new FilterCatalogItem { Brand = list.Brand, Kind = i.Kind, PartNo = i.PartNo, MakeGroup = i.Make, Applications = "", Source = "" };
                    db.FilterCatalog.Add(item);
                }
                item.MakerNo = i.MakerNo;
                item.CrossReference = i.CrossRef;
                item.Applications = i.Applications;
                item.ListPrice = i.Price;
                item.Source = list.Source;
            }
            // Remember it was loaded, so a restart never undoes a newer price list uploaded later
            db.PriceListImports.Add(new PriceListImport
            {
                Brand = list.Brand, FileName = name["Seed.".Length..], StorageKey = "", FileHash = marker, Status = PriceListImportStatus.Applied,
                ReaderChoice = "seed", Reader = "Bundled list", RowCount = list.Items.Count, AppliedAt = DateTime.UtcNow, AppliedSummary = "Loaded at start-up"
            });
            await db.SaveChangesAsync(ct);
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private record FilterPriceList(string Source, string Brand, List<FilterPriceListItem> Items);
    private record FilterPriceListItem(FilterKind Kind, string Make, string PartNo, string? MakerNo, string? CrossRef, string Applications, decimal? Price);

    private async Task SeedAdminAsync(CancellationToken ct)
    {
        if (await db.Users.AnyAsync(ct)) return;
        var password = configuration["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(password)) return;

        db.Users.Add(new User
        {
            Username = "admin",
            Email = configuration["Seed:AdminEmail"] ?? "admin@shop.local",
            FullName = "System Administrator",
            PasswordHash = passwordHasher.Hash(password),
            RoleId = 1,
            MustChangePassword = true // FR-SEC-23
        });
        await db.SaveChangesAsync(ct);
    }

    private async Task SeedSuppliersAsync(CancellationToken ct)
    {
        if (await db.Suppliers.AnyAsync(ct)) return;
        // The shop's main lubricant supplier (srs/08 §8.9)
        db.Suppliers.Add(new Supplier
        {
            Name = "S.B.D. Enterprises",
            ContactPerson = "Caltex Regional Ware House - Panadura",
            Phone = "0706623800",
            Phone2 = "0382282899",
            Email = "sbdcaltex@gmail.com",
            Address = "No 33/B, Pirivena Road, Molligoda, Wadduwa",
            PaymentTermsDays = 0,
            OurCustomerCode = "PAN0000000027",
            InvoiceDateFormat = "MM/dd/yyyy",
            ChequePayeeName = "SBD ENTERPRISES"
        });
        await db.SaveChangesAsync(ct);
    }

    private async Task SeedReferenceCatalogAsync(CancellationToken ct)
    {
        if (!await db.Brands.AnyAsync(ct))
        {
            db.Brands.AddRange(
                new Brand { Name = "Caltex", Kind = BrandKind.Lubricant, Country = "USA" },
                new Brand { Name = "Havoline", Kind = BrandKind.Lubricant, Country = "USA" },
                new Brand { Name = "Delo", Kind = BrandKind.Lubricant, Country = "USA" },
                new Brand { Name = "Toyota Genuine", Kind = BrandKind.Genuine, Country = "Japan" },
                new Brand { Name = "Suzuki Genuine", Kind = BrandKind.Genuine, Country = "Japan" },
                new Brand { Name = "Denso", Kind = BrandKind.Aftermarket, Country = "Japan" },
                new Brand { Name = "NGK", Kind = BrandKind.Aftermarket, Country = "Japan" },
                new Brand { Name = "Bosch", Kind = BrandKind.Aftermarket, Country = "Germany" },
                new Brand { Name = "Exide", Kind = BrandKind.Aftermarket, Country = "India" });
        }

        if (!await db.Vehicles.AnyAsync(ct))
        {
            db.Vehicles.AddRange(
                new Vehicle { Make = "Toyota", Model = "Axio", YearFrom = 2012, YearTo = 2017, EngineCode = "1NZ-FE", FuelType = "Petrol" },
                new Vehicle { Make = "Toyota", Model = "Hiace KDH", YearFrom = 2005, YearTo = 2019, EngineCode = "1KD-FTV", FuelType = "Diesel" },
                new Vehicle { Make = "Suzuki", Model = "Alto", YearFrom = 2014, YearTo = 2020, EngineCode = "K10B", FuelType = "Petrol" },
                new Vehicle { Make = "Suzuki", Model = "Wagon R", YearFrom = 2014, YearTo = 2022, EngineCode = "R06A", FuelType = "Petrol" },
                new Vehicle { Make = "Bajaj", Model = "RE Three-wheeler", YearFrom = 2010, FuelType = "Petrol" },
                new Vehicle { Make = "Honda", Model = "Fit GP5", YearFrom = 2013, YearTo = 2020, EngineCode = "LEB", FuelType = "Hybrid" });
        }

        await db.SaveChangesAsync(ct);
    }

}
