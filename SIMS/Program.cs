using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SIMS.Components;
using SIMS.Components.Account;
using SIMS.Data;
using SIMS.Endpoints;
using OfficeOpenXml; // Required for ExcelPackage

namespace SIMS
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            // --- FIX LICENSE ERROR HERE (Crucial Step) ---
            // This line sets the license context globally for the entire app startup.
            OfficeOpenXml.ExcelPackage.License.SetNonCommercialPersonal("Your Name or Organization");

            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.
            builder.Services.AddRazorComponents()
                .AddInteractiveServerComponents();

            builder.Services.AddCascadingAuthenticationState();
            builder.Services.AddScoped<IdentityUserAccessor>();
            builder.Services.AddScoped<IdentityRedirectManager>();
            builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();

            builder.Services.AddAuthentication(options =>
            {
                options.DefaultScheme = IdentityConstants.ApplicationScheme;
                options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
            })
                .AddIdentityCookies();

            var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
            builder.Services.AddDbContextFactory<ApplicationDbContext>(options =>
                options.UseSqlServer(connectionString));

            builder.Services.AddQuickGridEntityFrameworkAdapter();
            builder.Services.AddDatabaseDeveloperPageExceptionFilter();

            builder.Services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.SignIn.RequireConfirmedAccount = false;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredLength = 1;
                options.Password.RequiredUniqueChars = 0;
            })
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>()
                .AddSignInManager()
                .AddDefaultTokenProviders();

            builder.Services.AddSingleton<IEmailSender<ApplicationUser>, IdentityNoOpEmailSender>();
            builder.Services.AddHttpContextAccessor();

            var app = builder.Build();

            using (var scope = app.Services.CreateScope())
            {
                var services = scope.ServiceProvider;
                await UserSeeder.SeedRolesAndAdminAsync(services);
            }

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.UseMigrationsEndPoint();
            }
            else
            {
                app.UseExceptionHandler("/Error");
                app.UseHsts();
                app.UseMigrationsEndPoint();
            }

            app.UseHttpsRedirection();

            app.UseStaticFiles();
            app.UseAntiforgery();

            // --- EXPORT API ---
            app.MapGet("/api/grades/export", async (HttpContext http, ApplicationDbContext db) =>
            {
                try
                {
                    // Note: No need to set license here anymore as it's set in Main()

                    // 1. Get real data
                    var data = await db.Enrollments
                        .Include(e => e.Student)
                        .Include(e => e.Grades)
                        .OrderBy(e => e.Student.StudentId)
                        .ToListAsync();

                    using var package = new ExcelPackage();
                    var ws = package.Workbook.Worksheets.Add("Grade Report");

                    // 2. Header
                    ws.Cells[1, 1].Value = "EnrollmentId";
                    ws.Cells[1, 2].Value = "StudentCode";
                    ws.Cells[1, 3].Value = "Student Name";
                    // ws.Cells[1, 4].Value = "MidtermScore"; // Removed
                    ws.Cells[1, 4].Value = "FinalScore";
                    ws.Cells[1, 5].Value = "Total";
                    ws.Cells[1, 6].Value = "Rank";

                    // Format Header
                    using (var range = ws.Cells[1, 1, 1, 6])
                    {
                        range.Style.Font.Bold = true;
                        range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                        range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);
                    }

                    // 3. Data Rows
                    int row = 2;
                    foreach (var item in data)
                    {
                        var grade = item.Grades.FirstOrDefault();

                        ws.Cells[row, 1].Value = item.Id;
                        ws.Cells[row, 2].Value = item.Student?.StudentId;
                        ws.Cells[row, 3].Value = item.Student?.Name;
                        // ws.Cells[row, 4].Value = grade?.MidtermScore; // Removed
                        ws.Cells[row, 4].Value = grade?.FinalScore;
                        ws.Cells[row, 5].Value = grade?.TotalScore;
                        ws.Cells[row, 6].Value = grade?.LetterGrade;
                        row++;
                    }

                    ws.Cells.AutoFitColumns();

                    var bytes = package.GetAsByteArray();
                    http.Response.ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                    http.Response.Headers.ContentDisposition = $"attachment; filename=Grade_Report_{DateTime.Now:yyyyMMdd}.xlsx";
                    await http.Response.Body.WriteAsync(bytes);
                }
                catch (Exception ex)
                {
                    http.Response.StatusCode = 500;
                    await http.Response.WriteAsync("Error exporting data: " + ex.Message);
                }
            });

            // --- TEMPLATE DOWNLOAD API ---
            app.MapGet("/template/grade_import_template.xlsx", async (HttpContext http) =>
            {
                try
                {
                    using var package = new ExcelPackage();
                    var ws = package.Workbook.Worksheets.Add("Grades");

                    // Header row
                    ws.Cells[1, 1].Value = "EnrollmentId";
                    ws.Cells[1, 2].Value = "StudentCode";
                    // ws.Cells[1, 3].Value = "MidtermScore"; // Removed
                    ws.Cells[1, 3].Value = "FinalScore";

                    // Example row
                    ws.Cells[2, 1].Value = 123;
                    ws.Cells[2, 2].Value = "SE123456";
                    ws.Cells[2, 3].Value = 85;
                    // ws.Cells[2, 4].Value = 90; // Removed extra value

                    ws.Cells[1, 1, 1, 3].Style.Font.Bold = true;
                    ws.Cells.AutoFitColumns();

                    var bytes = package.GetAsByteArray();
                    http.Response.ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                    http.Response.Headers.ContentDisposition = "attachment; filename=grade_import_template.xlsx";
                    await http.Response.Body.WriteAsync(bytes);
                }
                catch (Exception ex)
                {
                    http.Response.StatusCode = 500;
                    await http.Response.WriteAsync("Error generating template: " + ex.Message);
                }
            });

            app.MapRazorComponents<App>()
                .AddInteractiveServerRenderMode();

            app.MapStudentEndpoints();
            app.MapAdditionalIdentityEndpoints();

            app.Run();
        }
    }
}