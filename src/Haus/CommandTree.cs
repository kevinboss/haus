using System.CommandLine;
using System.CommandLine.Help;
using System.CommandLine.StaticCompletions;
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
using Haus.Commands.Zha;
using Haus.Commands.Zone;

namespace Haus;

/// <summary>Every haus command, in the tree the command line parses.</summary>
public static class CommandTree
{
    public static RootCommand Build(IServiceProvider services)
    {
        var marketplace = new Command(
            "marketplace",
            "Manage Marketplace (HACS) repositories: custom integrations, cards and themes"
        )
        {
            MarketplaceListCommand.Define(services),
            MarketplaceGetCommand.Define(services),
            MarketplaceInstallCommand.Define(services),
            MarketplaceUninstallCommand.Define(services),
            new Command("custom", "Manage custom repositories")
            {
                MarketplaceCustomListCommand.Define(services),
                MarketplaceCustomAddCommand.Define(services),
                MarketplaceCustomDeleteCommand.Define(services),
            },
        };
        marketplace.Aliases.Add("hacs");

        var completions = new CompletionsCommandDefinition();
        CompletionsCommandParser.ConfigureCommand(completions);

        var root = new RootCommand("Command-line interface for Home Assistant")
        {
            OutputOptions.Json,
            OutputOptions.Porcelain,
            OutputOptions.Wide,
            LoginCommand.Define(services),
            StatusCommand.Define(services),
            new Command("log", "Inspect the Home Assistant error log")
            {
                LogCommand.Define(services),
            },
            new Command("template", "Render Jinja2 templates against current state")
            {
                TemplateCommand.Define(services),
            },
            new Command("logbook", "Browse the Home Assistant logbook")
            {
                LogbookListCommand.Define(services),
            },
            new Command("history", "Query state history") { HistoryGetCommand.Define(services) },
            new Command("config", "Inspect Home Assistant configuration")
            {
                ConfigCheckCommand.Define(services),
            },
            new Command("hass", "Control the Home Assistant instance (restart, stop, reload)")
            {
                HassRestartCommand.Define(services),
                HassStopCommand.Define(services),
                HassReloadCommand.Define(services),
            },
            new Command("automation", "Manage automations")
            {
                AutomationListCommand.Define(services),
                AutomationGetCommand.Define(services),
                AutomationTraceCommand.Define(services),
                AutomationToggleCommand.Define(services),
                AutomationEnableCommand.Define(services),
                AutomationDisableCommand.Define(services),
                AutomationCreateCommand.Define(services),
                AutomationUpdateCommand.Define(services),
                AutomationDeleteCommand.Define(services),
            },
            new Command("script", "Manage scripts")
            {
                ScriptListCommand.Define(services),
                ScriptGetCommand.Define(services),
                ScriptCreateCommand.Define(services),
                ScriptUpdateCommand.Define(services),
                ScriptDeleteCommand.Define(services),
            },
            new Command("scene", "Manage scenes (config and runtime)")
            {
                SceneListCommand.Define(services),
                SceneGetCommand.Define(services),
                SceneCreateCommand.Define(services),
                SceneUpdateCommand.Define(services),
                SceneDeleteCommand.Define(services),
                SceneActivateCommand.Define(services),
            },
            new Command("state", "Manage entity states")
            {
                StateListCommand.Define(services),
                StateGetCommand.Define(services),
                StateSetCommand.Define(services),
                StateDeleteCommand.Define(services),
            },
            new Command("event", "List and fire events")
            {
                EventListCommand.Define(services),
                EventFireCommand.Define(services),
            },
            new Command("device", "Manage the device registry")
            {
                DeviceListCommand.Define(services),
                DeviceGetCommand.Define(services),
                DeviceUpdateCommand.Define(services),
                DeviceEnableCommand.Define(services),
                DeviceDisableCommand.Define(services),
            },
            new Command("entity", "Manage entity registry")
            {
                EntityListCommand.Define(services),
                EntityGetCommand.Define(services),
                EntityUpdateCommand.Define(services),
                EntityEnableCommand.Define(services),
                EntityDisableCommand.Define(services),
                EntityHideCommand.Define(services),
                EntityShowCommand.Define(services),
                EntityDeleteCommand.Define(services),
            },
            new Command("area", "Manage areas (Settings → Areas & Zones)")
            {
                AreaListCommand.Define(services),
                AreaGetCommand.Define(services),
                AreaCreateCommand.Define(services),
                AreaUpdateCommand.Define(services),
                AreaDeleteCommand.Define(services),
            },
            new Command("label", "Manage labels and assign them to entities, areas, and devices")
            {
                LabelListCommand.Define(services),
                LabelGetCommand.Define(services),
                LabelCreateCommand.Define(services),
                LabelUpdateCommand.Define(services),
                LabelDeleteCommand.Define(services),
                LabelAssignCommand.Define(services),
                LabelRemoveCommand.Define(services),
            },
            new Command(
                "helper",
                "Create and manage UI helpers (input_boolean, counter, timer, ...)"
            )
            {
                HelperListCommand.Define(services),
                HelperGetCommand.Define(services),
                new Command("create", "Create a helper entity")
                {
                    HelperCreateBooleanCommand.Define(services),
                    HelperCreateTextCommand.Define(services),
                    HelperCreateNumberCommand.Define(services),
                    HelperCreateSelectCommand.Define(services),
                    HelperCreateDatetimeCommand.Define(services),
                    HelperCreateCounterCommand.Define(services),
                    HelperCreateTimerCommand.Define(services),
                },
                HelperUpdateCommand.Define(services),
                HelperDeleteCommand.Define(services),
            },
            new Command("service", "Call Home Assistant services")
            {
                ServiceListCommand.Define(services),
                ServiceCallCommand.Define(services),
            },
            new Command("update", "Check for available updates")
            {
                UpdateListCommand.Define(services),
                UpdateInstallCommand.Define(services),
            },
            new Command("dashboard", "Manage Lovelace dashboards")
            {
                DashboardListCommand.Define(services),
                DashboardGetCommand.Define(services),
                DashboardCreateCommand.Define(services),
                DashboardUpdateCommand.Define(services),
                DashboardDeleteCommand.Define(services),
                new Command("config", "Read and write dashboard view configuration")
                {
                    DashboardConfigGetCommand.Define(services),
                    DashboardConfigSaveCommand.Define(services),
                },
            },
            new Command("zone", "Manage geofence zones")
            {
                ZoneListCommand.Define(services),
                ZoneGetCommand.Define(services),
                ZoneCreateCommand.Define(services),
                ZoneUpdateCommand.Define(services),
                ZoneDeleteCommand.Define(services),
            },
            new Command(
                "integration",
                "Manage integration config entries (Settings → Devices & Services)"
            )
            {
                IntegrationListCommand.Define(services),
                IntegrationGetCommand.Define(services),
                IntegrationAddCommand.Define(services),
                IntegrationConfigureCommand.Define(services),
                IntegrationReloadCommand.Define(services),
                IntegrationEnableCommand.Define(services),
                IntegrationDisableCommand.Define(services),
                IntegrationDeleteCommand.Define(services),
                IntegrationReauthCommand.Define(services),
                IntegrationReconfigureCommand.Define(services),
                IntegrationDiagnosticsCommand.Define(services),
            },
            new Command("repair", "Inspect and resolve repair issues (Settings → Repairs)")
            {
                RepairListCommand.Define(services),
                RepairGetCommand.Define(services),
                RepairFixCommand.Define(services),
                RepairIgnoreCommand.Define(services),
                RepairUnignoreCommand.Define(services),
            },
            new Command("search", "Find what references an item")
            {
                SearchRelatedCommand.Define(services),
            },
            new Command("app", "Manage Home Assistant apps (Settings → Apps)")
            {
                AppListCommand.Define(services),
                AppGetCommand.Define(services),
                AppConfigureCommand.Define(services),
                AppStartCommand.Define(services),
                AppStopCommand.Define(services),
                AppRestartCommand.Define(services),
            },
            new Command("matter", "Pair Matter devices through the Matter integration")
            {
                MatterCommissionCommand.Define(services),
            },
            new Command("zha", "Manage ZHA Zigbee devices and native Zigbee groups")
            {
                new Command("device", "Inspect ZHA Zigbee devices")
                {
                    ZhaDeviceListCommand.Define(services),
                    ZhaDeviceGetCommand.Define(services),
                },
                ZhaPermitCommand.Define(services),
                new Command("group", "Manage ZHA Zigbee groups")
                {
                    ZhaGroupListCommand.Define(services),
                    ZhaGroupGetCommand.Define(services),
                    ZhaGroupCreateCommand.Define(services),
                    ZhaGroupDeleteCommand.Define(services),
                    new Command("member", "Add or remove ZHA Zigbee group members")
                    {
                        ZhaGroupMemberAddCommand.Define(services),
                        ZhaGroupMemberRemoveCommand.Define(services),
                    },
                },
            },
            new Command("backup", "Manage Home Assistant backups")
            {
                BackupListCommand.Define(services),
                BackupGetCommand.Define(services),
                BackupCreateCommand.Define(services),
                BackupDeleteCommand.Define(services),
            },
            marketplace,
            new Command("statistics", "Manage the recorder's long-term statistics")
            {
                StatisticsListCommand.Define(services),
                StatisticsValidateCommand.Define(services),
                StatisticsClearCommand.Define(services),
            },
            new Command("skill", "Install Haus integrations into AI tools")
            {
                SkillInstallCommand.Define(services),
            },
            completions,
        };
        root.Options.OfType<VersionOption>().Single().Aliases.Add("-v");
        var help = root.Options.OfType<HelpOption>().Single();
        help.Aliases.Remove("/h");
        help.Aliases.Remove("/?");
        return root;
    }
}
