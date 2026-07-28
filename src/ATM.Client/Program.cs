using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using ATM.Client;
using ATM.Client.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp =>
{
    var baseAddress = new Uri("https://localhost:5037");
    var httpClient = new HttpClient { BaseAddress = baseAddress };
    return httpClient;
});

builder.Services.AddScoped<AtmApiClient>();
builder.Services.AddScoped<NotificationService>();

await builder.Build().RunAsync();
