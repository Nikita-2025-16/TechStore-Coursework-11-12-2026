using TechStore.Services;

var builder = WebApplication.CreateBuilder(args);
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = System.Globalization.CultureInfo.InvariantCulture;
// Razor Pages
builder.Services.AddRazorPages();

// Сесії (для кошика) — зберігаються у пам'яті сервера
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(2);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true; // кошик працює без згоди на cookie
    options.Cookie.Name = ".TechStore.Session";
});

// Єдиний сервіс з усіма SQL-запитами
builder.Services.AddSingleton<DatabaseService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseSession();       // ВАЖЛИВО: після UseRouting і до MapRazorPages
app.UseAuthorization();

app.MapRazorPages();

app.Run();