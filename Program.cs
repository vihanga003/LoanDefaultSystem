using DinkToPdf;
using DinkToPdf.Contracts;
using LoanDefaultSystem.Data;
using LoanDefaultSystem.Models;
using LoanDefaultSystem.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite("Data Source=LoanDefaultDB.db"));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = false;
    options.Password.RequiredLength = 6;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireLowercase = false;
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedAccount = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.AddHttpClient();
builder.Services.AddScoped<IEmailService, EmailService>();

var pdfTools = new PdfTools();
builder.Services.AddSingleton(typeof(IConverter), new SynchronizedConverter(pdfTools));

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.SlidingExpiration = true;
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// Create database and seed users
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<ApplicationDbContext>();
    var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

    await context.Database.EnsureCreatedAsync();

    // Create roles
    string[] roles = { "Admin", "CreditOfficer", "Customer" };
    foreach (var role in roles)
    {
        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new IdentityRole(role));
            Console.WriteLine($"Created role: {role}");
        }
    }

    // Create Admin User
    var adminEmail = "admin@loanpredictor.com";
    var adminUser = await userManager.FindByEmailAsync(adminEmail);
    if (adminUser == null)
    {
        adminUser = new ApplicationUser
        {
            UserName = adminEmail,
            Email = adminEmail,
            FullName = "System Administrator",
            IsApproved = true,
            EmailConfirmed = true
        };
        var result = await userManager.CreateAsync(adminUser, "Admin@123");
        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(adminUser, "Admin");
            Console.WriteLine("Admin created: admin@loanpredictor.com / Admin@123");
        }
    }

    // Create Credit Officer User
    var officerEmail = "officer@loanpredictor.com";
    var officerUser = await userManager.FindByEmailAsync(officerEmail);
    if (officerUser == null)
    {
        officerUser = new ApplicationUser
        {
            UserName = officerEmail,
            Email = officerEmail,
            FullName = "Credit Officer",
            IsApproved = true,
            EmailConfirmed = true
        };
        var result = await userManager.CreateAsync(officerUser, "Officer@123");
        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(officerUser, "CreditOfficer");
            Console.WriteLine("Credit Officer created: officer@loanpredictor.com / Officer@123");
        }
    }

    // Create Customer User
    var customerEmail = "customer@loanpredictor.com";
    var customerUser = await userManager.FindByEmailAsync(customerEmail);
    if (customerUser == null)
    {
        customerUser = new ApplicationUser
        {
            UserName = customerEmail,
            Email = customerEmail,
            FullName = "Test Customer",
            IsApproved = true,
            EmailConfirmed = true
        };
        var result = await userManager.CreateAsync(customerUser, "Customer@123");
        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(customerUser, "Customer");
            Console.WriteLine("Customer created: customer@loanpredictor.com / Customer@123");

            var bankCustomer = new BankCustomer
            {
                UserId = customerUser.Id,
                Email = customerEmail,
                FullName = "Test Customer",
                CustomerEmail = customerEmail,
                CustomerFullName = "Test Customer",
                AnnualIncome = 75000,
                EmploymentType = "Full-time",
                JobTitle = "Software Engineer",
                CompanyName = "Tech Solutions",
                NumberOfDependents = 2,
                MaritalStatus = "Married",
                HasBankAccount = true,
                IsVerified = true,
                IsApproved = true,
                CreditScoreBand = "Good",
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };
            context.BankCustomers.Add(bankCustomer);
            await context.SaveChangesAsync();
        }
    }

    // Create Demo Customer
    var demoEmail = "demo@customer.com";
    var demoUser = await userManager.FindByEmailAsync(demoEmail);
    if (demoUser == null)
    {
        demoUser = new ApplicationUser
        {
            UserName = demoEmail,
            Email = demoEmail,
            FullName = "Demo Customer",
            IsApproved = true,
            EmailConfirmed = true
        };
        var result = await userManager.CreateAsync(demoUser, "Demo@123");
        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(demoUser, "Customer");

            var bankCustomer = new BankCustomer
            {
                UserId = demoUser.Id,
                Email = demoEmail,
                FullName = "Demo Customer",
                CustomerEmail = demoEmail,
                CustomerFullName = "Demo Customer",
                AnnualIncome = 65000,
                EmploymentType = "Full-time",
                JobTitle = "Software Developer",
                CompanyName = "Tech Corp",
                NumberOfDependents = 1,
                MaritalStatus = "Married",
                HasBankAccount = true,
                IsVerified = true,
                IsApproved = true,
                CreditScoreBand = "Good",
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };
            context.BankCustomers.Add(bankCustomer);
            await context.SaveChangesAsync();

            Console.WriteLine("Demo Customer created: demo@customer.com / Demo@123");
        }
    }

    Console.WriteLine("=========================================");
    Console.WriteLine("LOGIN CREDENTIALS:");
    Console.WriteLine("=========================================");
    Console.WriteLine("ADMIN:");
    Console.WriteLine("  Email: admin@loanpredictor.com");
    Console.WriteLine("  Password: Admin@123");
    Console.WriteLine("");
    Console.WriteLine("CREDIT OFFICER:");
    Console.WriteLine("  Email: officer@loanpredictor.com");
    Console.WriteLine("  Password: Officer@123");
    Console.WriteLine("");
    Console.WriteLine("CUSTOMER:");
    Console.WriteLine("  Email: customer@loanpredictor.com");
    Console.WriteLine("  Password: Customer@123");
    Console.WriteLine("");
    Console.WriteLine("DEMO CUSTOMER:");
    Console.WriteLine("  Email: demo@customer.com");
    Console.WriteLine("  Password: Demo@123");
    Console.WriteLine("=========================================");
}

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}");

app.Run();