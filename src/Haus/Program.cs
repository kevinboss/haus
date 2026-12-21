using Haus;
using Haus.Auth;
using Haus.Commands;
using Haus.Commands.Skill;
using Haus.HassClient;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddSingleton<AuthService>();
services.AddSingleton<IAuthService>(sp => sp.GetRequiredService<AuthService>());
services.AddSingleton<ITokenProvider>(sp => sp.GetRequiredService<AuthService>());
services.AddHassClient();
var provider = services.BuildServiceProvider();

var exitCode = await Cli.InvokeAsync(
    Cli.Parse(CommandTree.Build(provider), args.Length == 0 ? ["--help"] : args)
);
if (SkillInstallCommand.Home() is { } home)
    SkillHint.Write(
        Environment.GetEnvironmentVariable,
        home,
        Path.GetDirectoryName(TokenStore.FilePath)
    );
return exitCode;
