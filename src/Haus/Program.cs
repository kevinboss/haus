using Haus.Auth;
using Haus.Commands;
using Haus.Commands.App;
using Haus.Commands.Area;
using Haus.Commands.Automation;
using Haus.Commands.Backup;
using Haus.Commands.Config;
using Haus.Commands.Dashboard;
using Haus.Commands.Device;
using Haus.Commands.Entity;
using Haus.Commands.Event;
using Haus.Commands.Hass;
using Haus.Commands.Helper;
using Haus.Commands.History;
using Haus.Commands.Integration;
using Haus.Commands.Label;
using Haus.Commands.Log;
using Haus.Commands.Logbook;
using Haus.Commands.Marketplace;
using Haus.Commands.Matter;
using Haus.Commands.Repair;
using Haus.Commands.Scene;
using Haus.Commands.Script;
using Haus.Commands.Search;
using Haus.Commands.Service;
using Haus.Commands.Skill;
using Haus.Commands.State;
using Haus.Commands.Statistics;
using Haus.Commands.Template;
using Haus.Commands.Update;
using Haus.Commands.Zone;
using Haus.HassClient;
using Microsoft.Extensions.DependencyInjection;
using Spectre.Console.Cli;

var services = new ServiceCollection();
services.AddSingleton<AuthService>();
services.AddSingleton<IAuthService>(sp => sp.GetRequiredService<AuthService>());
services.AddSingleton<ITokenProvider>(sp => sp.GetRequiredService<AuthService>());
services.AddHassClient();

var registrar = new TypeRegistrar(services);
var app = new CommandApp(registrar);

app.Configure(config =>
{
    config.SetApplicationName("haus");
    config.UseStrictParsing();
    config.UseAssemblyInformationalVersion();
    config
        .AddCommand<LoginCommand>("login")
        .WithDescription("Authenticate with Home Assistant via OAuth2 browser login");
    config
        .AddCommand<StatusCommand>("status")
        .WithDescription("Check Home Assistant API connectivity");
    config.AddCommand<LogCommand>("log").WithDescription("Show the Home Assistant error log");
    config
        .AddCommand<TemplateCommand>("template")
        .WithDescription("Render a Jinja2 template against current state");
    config.AddBranch("logbook", lb =>
    {
        lb.SetDescription("Browse the Home Assistant logbook");
        lb.AddCommand<LogbookListCommand>("list").WithDescription("List logbook entries");
    });
    config.AddBranch("history", hist =>
    {
        hist.SetDescription("Query state history");
        hist.AddCommand<HistoryGetCommand>("get")
            .WithDescription("Get state history for an entity");
    });
    config.AddBranch("config", cfg =>
    {
        cfg.SetDescription("Inspect Home Assistant configuration");
        cfg.AddCommand<ConfigCheckCommand>("check")
            .WithDescription("Validate the current configuration");
    });
    config.AddBranch("hass", hass =>
    {
        hass.SetDescription("Control the Home Assistant instance (restart, stop, reload)");
        hass.AddCommand<HassRestartCommand>("restart")
            .WithDescription("Restart Home Assistant (homeassistant.restart)");
        hass.AddCommand<HassStopCommand>("stop")
            .WithDescription("Stop Home Assistant (homeassistant.stop)");
        hass.AddCommand<HassReloadCommand>("reload")
            .WithDescription(
                "Reload a domain's config (automation, script, template, ...), 'all', or 'core'"
            );
    });
    config.AddBranch("automation", auto =>
    {
        auto.SetDescription("Manage automations");
        auto.AddCommand<AutomationListCommand>("list").WithDescription("List all automations");
        auto.AddCommand<AutomationGetCommand>("get")
            .WithDescription("Get automation configuration");
        auto.AddCommand<AutomationTraceCommand>("trace")
            .WithDescription("View recent execution traces");
        auto.AddCommand<AutomationToggleCommand>("toggle")
            .WithDescription("Toggle an automation on/off");
        auto.AddCommand<AutomationEnableCommand>("enable").WithDescription("Enable an automation");
        auto.AddCommand<AutomationDisableCommand>("disable")
            .WithDescription("Disable an automation");
        auto.AddCommand<AutomationCreateCommand>("create")
            .WithDescription("Create a new automation from a JSON configuration");
        auto.AddCommand<AutomationUpdateCommand>("update")
            .WithDescription("Update an automation's configuration");
        auto.AddCommand<AutomationDeleteCommand>("delete").WithDescription("Delete an automation");
    });
    config.AddBranch("script", scr =>
    {
        scr.SetDescription("Manage scripts");
        scr.AddCommand<ScriptListCommand>("list").WithDescription("List all scripts");
        scr.AddCommand<ScriptGetCommand>("get").WithDescription("Get script configuration");
        scr.AddCommand<ScriptCreateCommand>("create")
            .WithDescription("Create a new script from a JSON configuration");
        scr.AddCommand<ScriptUpdateCommand>("update")
            .WithDescription("Update a script's configuration");
        scr.AddCommand<ScriptDeleteCommand>("delete").WithDescription("Delete a script");
    });
    config.AddBranch("scene", scn =>
    {
        scn.SetDescription("Manage scenes (config and runtime)");
        scn.AddCommand<SceneListCommand>("list")
            .WithDescription("List all scenes (config + runtime)");
        scn.AddCommand<SceneGetCommand>("get").WithDescription("Get scene details");
        scn.AddCommand<SceneCreateCommand>("create")
            .WithDescription("Create a new scene from a JSON configuration");
        scn.AddCommand<SceneUpdateCommand>("update").WithDescription("Update a config scene");
        scn.AddCommand<SceneDeleteCommand>("delete").WithDescription("Delete a config scene");
        scn.AddCommand<SceneActivateCommand>("activate")
            .WithDescription("Activate a scene (wraps scene.turn_on)");
    });
    config.AddBranch("state", state =>
    {
        state.SetDescription("Manage entity states");
        state.AddCommand<StateListCommand>("list").WithDescription("List all entity states");
        state
            .AddCommand<StateGetCommand>("get")
            .WithDescription("Get state and attributes of an entity");
        state.AddCommand<StateSetCommand>("set").WithDescription("Set state of an entity");
        state
            .AddCommand<StateDeleteCommand>("delete")
            .WithDescription("Remove an entity from the state machine");
    });
    config.AddBranch("event", evt =>
    {
        evt.SetDescription("List and fire events");
        evt.AddCommand<EventListCommand>("list").WithDescription("List event types");
        evt.AddCommand<EventFireCommand>("fire").WithDescription("Fire a custom event");
    });
    config.AddBranch("device", dev =>
    {
        dev.SetDescription("Manage the device registry");
        dev.AddCommand<DeviceListCommand>("list").WithDescription("List all devices");
        dev.AddCommand<DeviceGetCommand>("get").WithDescription("Show device registry details");
        dev.AddCommand<DeviceUpdateCommand>("update")
            .WithDescription("Update a device (name, area, disable/enable)");
    });
    config.AddBranch("entity", ent =>
    {
        ent.SetDescription("Manage entity registry");
        ent.AddCommand<EntityListCommand>("list")
            .WithDescription("List all registered entities (including disabled/hidden)");
        ent.AddCommand<EntityGetCommand>("get")
            .WithDescription("Show registry metadata for an entity");
        ent.AddCommand<EntityRenameCommand>("rename")
            .WithDescription("Rename an entity's display name");
        ent.AddCommand<EntityRenameIdCommand>("rename-id")
            .WithDescription("Rename an entity's ID (references elsewhere are not updated)");
        ent.AddCommand<EntityUpdateCommand>("update")
            .WithDescription(
                "Update an entity's registry fields (name, icon, area, disable, hide, new ID)"
            );
        ent.AddCommand<EntityDeleteCommand>("delete")
            .WithDescription("Remove an entity from the registry");
    });
    config.AddBranch("area", area =>
    {
        area.SetDescription("Manage areas (Settings → Areas & Zones)");
        area.AddCommand<AreaListCommand>("list").WithDescription("List all areas");
        area.AddCommand<AreaGetCommand>("get").WithDescription("Show area registry details");
        area.AddCommand<AreaCreateCommand>("create").WithDescription("Create a new area");
        area.AddCommand<AreaUpdateCommand>("update")
            .WithDescription("Update an area (name, icon, floor)");
        area.AddCommand<AreaDeleteCommand>("delete").WithDescription("Delete an area");
    });
    config.AddBranch("label", label =>
    {
        label.SetDescription("Manage labels and assign them to entities and areas");
        label.AddCommand<LabelListCommand>("list").WithDescription("List all labels");
        label.AddCommand<LabelGetCommand>("get").WithDescription("Show label registry details");
        label.AddCommand<LabelCreateCommand>("create").WithDescription("Create a new label");
        label
            .AddCommand<LabelUpdateCommand>("update")
            .WithDescription("Update a label (name, color, icon, description)");
        label.AddCommand<LabelDeleteCommand>("delete").WithDescription("Delete a label");
        label
            .AddCommand<LabelAssignCommand>("assign")
            .WithDescription("Assign a label to entities and/or areas");
        label
            .AddCommand<LabelRemoveCommand>("remove")
            .WithDescription("Remove a label from entities and/or areas");
    });
    config.AddBranch("helper", h =>
    {
        h.SetDescription("Create and manage UI helpers (input_boolean, counter, timer, ...)");
        h.AddCommand<HelperListCommand>("list")
            .WithDescription("List all helpers across input_*, counter, timer");
        h.AddCommand<HelperDeleteCommand>("delete").WithDescription("Delete a helper");
        h.AddCommand<HelperCreateBooleanCommand>("create-boolean")
            .WithDescription("Create an input_boolean");
        h.AddCommand<HelperCreateTextCommand>("create-text")
            .WithDescription("Create an input_text");
        h.AddCommand<HelperCreateNumberCommand>("create-number")
            .WithDescription("Create an input_number");
        h.AddCommand<HelperCreateSelectCommand>("create-select")
            .WithDescription("Create an input_select");
        h.AddCommand<HelperCreateDatetimeCommand>("create-datetime")
            .WithDescription("Create an input_datetime");
        h.AddCommand<HelperCreateCounterCommand>("create-counter")
            .WithDescription("Create a counter");
        h.AddCommand<HelperCreateTimerCommand>("create-timer").WithDescription("Create a timer");
    });
    config.AddBranch("service", svc =>
    {
        svc.SetDescription("Call Home Assistant services");
        svc.AddCommand<ServiceListCommand>("list")
            .WithDescription("List available services by domain");
        svc.AddCommand<ServiceCallCommand>("call")
            .WithDescription("Call a service (e.g. light.turn_on, vacuum.start)");
    });
    config.AddBranch("update", upd =>
    {
        upd.SetDescription("Check for available updates");
        upd.AddCommand<UpdateListCommand>("list")
            .WithDescription("List update entities and their availability");
        upd.AddCommand<UpdateInstallCommand>("install")
            .WithDescription("Install an available update");
    });
    config.AddBranch("dashboard", dash =>
    {
        dash.SetDescription("Manage Lovelace dashboards");
        dash.AddCommand<DashboardListCommand>("list").WithDescription("List dashboards");
        dash.AddCommand<DashboardGetCommand>("get")
            .WithDescription("Get dashboard registry props and view summary");
        dash.AddCommand<DashboardCreateCommand>("create")
            .WithDescription("Create a new storage-mode dashboard");
        dash.AddCommand<DashboardUpdateCommand>("update")
            .WithDescription("Update a dashboard's registry props (title, icon, sidebar, admin)");
        dash.AddCommand<DashboardDeleteCommand>("delete").WithDescription("Delete a dashboard");
        dash.AddBranch("config", cfg =>
        {
            cfg.SetDescription("Read and write dashboard view configuration");
            cfg.AddCommand<DashboardConfigGetCommand>("get")
                .WithDescription("Get dashboard config (views/cards)");
            cfg.AddCommand<DashboardConfigSaveCommand>("save")
                .WithDescription("Replace a dashboard's config (views/cards)");
        });
    });
    config.AddBranch("zone", zone =>
    {
        zone.SetDescription("Manage geofence zones");
        zone.AddCommand<ZoneListCommand>("list").WithDescription("List all zones");
        zone.AddCommand<ZoneGetCommand>("get").WithDescription("Show full zone details");
        zone.AddCommand<ZoneUpdateCommand>("update")
            .WithDescription("Update a zone (radius, coordinates, icon, passive flag)");
    });
    config.AddBranch("integration", integ =>
    {
        integ.SetDescription("Manage integration config entries (Settings → Devices & Services)");
        integ
            .AddCommand<IntegrationListCommand>("list")
            .WithDescription("List all integration config entries");
        integ
            .AddCommand<IntegrationGetCommand>("get")
            .WithDescription("Show config entry details and its options schema");
        integ
            .AddCommand<IntegrationConfigureCommand>("configure")
            .WithDescription("Submit options for an integration config entry");
        integ
            .AddCommand<IntegrationReloadCommand>("reload")
            .WithDescription("Reload a config entry (the UI's reload button)");
        integ
            .AddCommand<IntegrationEnableCommand>("enable")
            .WithDescription("Enable a disabled config entry");
        integ
            .AddCommand<IntegrationDisableCommand>("disable")
            .WithDescription("Disable a config entry without removing it");
        integ
            .AddCommand<IntegrationRemoveCommand>("remove")
            .WithDescription("Uninstall a config entry");
        integ
            .AddCommand<IntegrationReauthCommand>("reauth")
            .WithDescription(
                "Complete a pending reauthentication flow (fixes credential/401 failures)"
            );
        integ
            .AddCommand<IntegrationReconfigureCommand>("reconfigure")
            .WithDescription("Change a config entry's connection settings (host, credentials)");
        integ
            .AddCommand<IntegrationDiagnosticsCommand>("diagnostics")
            .WithDescription("Dump the integration's redacted diagnostics JSON");
    });
    config.AddBranch("repair", repair =>
    {
        repair.SetDescription("Inspect and resolve repair issues (Settings → Repairs)");
        repair
            .AddCommand<RepairListCommand>("list")
            .WithDescription("List all repair issues raised by integrations");
        repair
            .AddCommand<RepairGetCommand>("get")
            .WithDescription("Show an issue's details and the integration's issue data");
        repair
            .AddCommand<RepairFixCommand>("fix")
            .WithDescription("Run an issue's fix flow (confirm-only repairs complete in one step)");
        repair
            .AddCommand<RepairIgnoreCommand>("ignore")
            .WithDescription("Dismiss an issue so it stops being reported");
        repair
            .AddCommand<RepairUnignoreCommand>("unignore")
            .WithDescription("Surface a previously dismissed issue again");
    });
    config.AddBranch("search", search =>
    {
        search.SetDescription("Find what references an item");
        search
            .AddCommand<SearchRelatedCommand>("related")
            .WithDescription(
                "List automations, scripts, devices, areas and other items related to an item"
            );
    });
    config.AddBranch("app", app =>
    {
        app.SetDescription("Manage Home Assistant apps (Settings → Apps)");
        app.AddCommand<AppListCommand>("list")
            .WithDescription("List installed apps with state and version");
        app.AddCommand<AppGetCommand>("get")
            .WithDescription("Show an app's details and current options");
        app.AddCommand<AppConfigureCommand>("configure")
            .WithDescription("Change an app's options (unlisted options are kept)");
        app.AddCommand<AppStartCommand>("start").WithDescription("Start an app");
        app.AddCommand<AppStopCommand>("stop").WithDescription("Stop an app");
        app.AddCommand<AppRestartCommand>("restart").WithDescription("Restart an app");
    });
    config.AddBranch("matter", matter =>
    {
        matter.SetDescription("Pair Matter devices through the Matter integration");
        matter
            .AddCommand<MatterCommissionCommand>("commission")
            .WithDescription("Commission a new Matter device with its setup code");
    });
    config.AddBranch("backup", backup =>
    {
        backup.SetDescription("Manage Home Assistant backups");
        backup.AddCommand<BackupListCommand>("list").WithDescription("List all backups");
        backup.AddCommand<BackupGetCommand>("get").WithDescription("Show backup manifest details");
        backup
            .AddCommand<BackupCreateCommand>("create")
            .WithDescription("Create a backup (--partial for config-only, else full)");
        backup.AddCommand<BackupDeleteCommand>("delete").WithDescription("Delete a backup");
    });
    config
        .AddBranch("marketplace", marketplace =>
        {
            marketplace.SetDescription(
                "Manage Marketplace (HACS) repositories: custom integrations, cards and themes"
            );
            marketplace
                .AddCommand<MarketplaceListCommand>("list")
                .WithDescription("List installed repositories, or the whole catalog with --all");
            marketplace
                .AddCommand<MarketplaceGetCommand>("get")
                .WithDescription("Show one repository's details");
            marketplace
                .AddCommand<MarketplaceInstallCommand>("install")
                .WithDescription("Install a repository, or update it to the latest release");
            marketplace
                .AddCommand<MarketplaceUninstallCommand>("uninstall")
                .WithDescription("Uninstall a repository");
            marketplace.AddBranch("custom", custom =>
            {
                custom.SetDescription("Manage custom repositories");
                custom
                    .AddCommand<MarketplaceCustomListCommand>("list")
                    .WithDescription("List the custom repositories");
                custom
                    .AddCommand<MarketplaceCustomAddCommand>("add")
                    .WithDescription("Add a GitHub repository to the Marketplace");
                custom
                    .AddCommand<MarketplaceCustomRemoveCommand>("remove")
                    .WithDescription("Remove a custom repository");
            });
        })
        .WithAlias("hacs");
    config.AddBranch("statistics", statistics =>
    {
        statistics.SetDescription("Manage the recorder's long-term statistics");
        statistics
            .AddCommand<StatisticsListCommand>("list")
            .WithDescription("List the statistics the recorder keeps");
        statistics
            .AddCommand<StatisticsValidateCommand>("validate")
            .WithDescription("Show the issues Developer tools → Statistics shows");
        statistics
            .AddCommand<StatisticsClearCommand>("clear")
            .WithDescription("Delete the long-term statistics of IDs, globs or --orphaned");
    });
    config.AddBranch("skill", skill =>
    {
        skill.SetDescription("Install Haus integrations into AI tools");
        skill
            .AddCommand<SkillInstallCommand>("install")
            .WithDescription("Install the Haus skill into Claude Code (~/.claude/skills/haus/)");
    });
});

return app.Run(args);
