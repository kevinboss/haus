using Haus;
using Haus.Auth;
using Haus.Commands;
using Haus.HassClient;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddSingleton<AuthService>();
services.AddSingleton<IAuthService>(sp => sp.GetRequiredService<AuthService>());
services.AddSingleton<ITokenProvider>(sp => sp.GetRequiredService<AuthService>());
services.AddHassClient();
var provider = services.BuildServiceProvider();

return await Cli.InvokeAsync(
    Cli.Parse(CommandTree.Build(provider), args.Length == 0 ? ["--help"] : args)
);
