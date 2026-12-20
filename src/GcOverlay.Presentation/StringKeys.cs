namespace GcOverlay.Presentation;

/// <summary>Every UI text key used by the view-models and views. Each one must exist in <c>Strings/en.json</c> (tested).</summary>
public static class StringKeys
{
    public const string AppName = "app.name";

    // Player rows
    public const string HeroPending = "row.heroPending";
    public const string UnknownHero = "row.unknownHero";
    public const string Party = "row.party";
    public const string PartyWith = "row.partyWith";
    public const string NoGames = "row.noGames";

    // Header and columns
    public const string HeaderLastGames = "header.lastGames";
    public const string HeaderLoadingPlayers = "header.loadingPlayers";
    public const string ColumnYourTeam = "column.yourTeam";
    public const string ColumnEnemies = "column.enemies";
    public const string ColumnRadiant = "column.radiant";
    public const string ColumnDire = "column.dire";

    // Details list
    public const string DetailsVsSameHeroAndRank = "details.vsSameHeroAndRank";
    public const string DetailsVsSameHero = "details.vsSameHero";
    public const string DetailsSolo = "details.solo";
    public const string DetailsInParty = "details.inParty";
    public const string DetailsHiddenData = "details.hiddenData";

    // Relative time
    public const string TimeJustNow = "time.justNow";
    public const string TimeMinutesAgo = "time.minutesAgo";
    public const string TimeHoursAgo = "time.hoursAgo";
    public const string TimeDaysAgo = "time.daysAgo";

    // Investigation table
    public const string InvestigationAccountAge = "investigation.accountAge";
    public const string InvestigationLevel = "investigation.level";
    public const string InvestigationGames = "investigation.games";
    public const string InvestigationDotaHours = "investigation.dotaHours";
    public const string InvestigationFriends = "investigation.friends";
    public const string InvestigationMedal = "investigation.medal";
    public const string InvestigationPartnerOf = "investigation.partnerOf";
    public const string InvestigationHidden = "investigation.hidden";
    public const string InvestigationNone = "investigation.none";
    public const string InvestigationDays = "investigation.days";

    // Errors (the core reports error.rateLimited and error.loadFailed)
    public const string ErrorRateLimited = "error.rateLimited";
    public const string ErrorLoadFailed = "error.loadFailed";
    public const string ErrorGaveUp = "error.gaveUp";
    public const string ErrorGaveUpLimited = "error.gaveUpLimited";
    public const string ErrorDailyLimit = "error.dailyLimit";

    // Notices
    public const string NoticeNeedsSteamKey = "notice.needsSteamKey";
    public const string NoticeStratzFallback = "notice.stratzFallback";
    public const string NoticeStratzLimited = "notice.stratzLimited";
    public const string NoticeSteamKeyRejected = "notice.steamKeyRejected";
    public const string NoticeSteamLimited = "notice.steamLimited";
    public const string NoticeDailyLimit = "notice.dailyLimit";
    public const string NoticeFeedPortTaken = "notice.feedPortTaken";
    public const string NoticeWaitingForPlayers = "notice.waitingForPlayers";

    // Overlay window

    // Options window
    public const string OptionsTitle = "options.title";
    public const string OptionsCheck = "options.check";

    // Check buttons for API keys
    public const string CheckChecking = "check.checking";
    public const string CheckWorks = "check.works";
    public const string CheckRejectedKey = "check.rejectedKey";
    public const string CheckRejectedToken = "check.rejectedToken";
    public const string CheckLimited = "check.limited";
    public const string CheckUnreachable = "check.unreachable";
    public const string CheckEmptyKey = "check.emptyKey";
    public const string CheckEmptyToken = "check.emptyToken";
    public const string OptionsChange = "options.change";
    public const string OptionsPressKeys = "options.pressKeys";
    public const string OptionsSteamKey = "options.steamKey";
    public const string OptionsSteamKeyHint = "options.steamKeyHint";
    public const string OptionsStratzToken = "options.stratzToken";
    public const string OptionsStratzTokenHint = "options.stratzTokenHint";
    public const string OptionsOpenDotaKey = "options.openDotaKey";
    public const string OptionsOpenDotaKeyHint = "options.openDotaKeyHint";
    public const string OptionsFeedInstalled = "options.feedInstalled";
    public const string OptionsFeedNotInstalled = "options.feedNotInstalled";
    public const string OptionsFeedDotaNotFound = "options.feedDotaNotFound";
    public const string OptionsReinstall = "options.reinstall";
    public const string OptionsCondebugActive = "options.condebugActive";
    public const string OptionsCondebugNotNeeded = "options.condebugNotNeeded";
    public const string OptionsCheckUpdates = "options.checkUpdates";
    public const string OptionsSave = "options.save";
    public const string OptionsCancel = "options.cancel";

    // Update results
    public const string UpdateChecking = "update.checking";
    public const string UpdateUpToDate = "update.upToDate";
    public const string UpdateAvailable = "update.available";
    public const string UpdateNoReleases = "update.noReleases";
    public const string UpdateFailed = "update.failed";
    public const string UpdateInstall = "update.install";
    public const string UpdateDownloading = "update.downloading";
    public const string UpdateInstalling = "update.installing";
    public const string UpdateDownloadFailed = "update.downloadFailed";

    // Support row

    // Tray
    public const string TrayOptions = "tray.options";
    public const string TrayToggle = "tray.toggle";
    public const string TrayQuit = "tray.quit";
    public const string TrayUpdateAvailable = "tray.updateAvailable";
    public const string TrayUpdating = "tray.updating";
    public const string TrayUpdated = "tray.updated";

    // First run
    public const string FirstRunTitle = "firstrun.title";
    public const string FirstRunBorderless = "firstrun.borderless";
    public const string FirstRunKeys = "firstrun.keys";
    public const string FirstRunInstall = "firstrun.install";
    public const string FirstRunChooseFolder = "firstrun.chooseFolder";
    public const string FirstRunDone = "firstrun.done";

    // Where keys are safe to paste (design: proving a download is genuine)
}
