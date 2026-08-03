namespace DouyinMonitor.ConfigService;

/// <summary>
/// Handles config version migration between schema versions.
/// </summary>
public static class ConfigMigration
{
    /// <summary>
    /// Migrate config from older versions to current. Returns true if migration was performed.
    /// </summary>
    public static bool Migrate(AppConfig config)
    {
        var migrated = false;

        // v1.0 → v2.0: Add missing fields with defaults
        if (string.IsNullOrEmpty(config.Version) || config.Version == "1.0")
        {
            if (config.Application is null)
            {
                config.Application = new ApplicationConfig();
                migrated = true;
            }

            if (config.WatchDog is null)
            {
                config.WatchDog = new WatchDogConfig();
                migrated = true;
            }

            config.Version = "2.0";
            migrated = true;
        }

        return migrated;
    }
}
