using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using RadioSimulator.Ui;
using RadioSimulator.Ui.Localization;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<Routes>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");
builder.Services.AddRadioSimulatorUi();

var host = builder.Build();
await host.Services.GetRequiredService<LanguagePreference>().ApplyAsync();
await host.RunAsync();
