using System;
using System.Collections.Generic;
using UnityEngine;
using RelativisticTrader.Core;

public enum PointAssist { Off, Prograde, Retrograde, Target }

/// <summary>
/// Flies the ship. Reads the keys, turns them into thrust and rotation, and steps the physics core
/// in the ship's own proper time. All the relativity lives in ShipState; this script only feeds it.
///
/// Ship axes: +x is right, +y is up, and forward is -z (a right-handed frame).
/// Pitch, yaw and roll are rotations about the ship's own axes.
/// </summary>
[RequireComponent(typeof(SkyView))]
[RequireComponent(typeof(FlightHud))]
public class ShipController : MonoBehaviour
{
    [Header("Data")]
    [Tooltip("Universe Seed: Decides which stations exist, what they are and how their markets wander. 0 is the original world. Change it before pressing Play.")]
    public int universeSeed = 0;
    [Tooltip("Star Data: Drag Assets/Data/stars.bytes here. In the editor it is found automatically if left empty.")]
    public TextAsset starData;

    [Header("Ship")]
    [Tooltip("Max Acceleration G: Acceleration at full throttle, in g.")]
    public float maxAccelerationG = 10f;
    [Tooltip("Allow Reverse Thrust: Off: the main drive only pushes forward, so you brake by flipping the ship round.")]
    public bool allowReverseThrust = false;
    [Tooltip("Reaction Drive G: Acceleration of the reaction drives at full push, in g. They are the local engines: forward, back, sideways, up and down (H N J L I K). They work at any speed.")]
    public float reactionDriveG = 1f;
    [Tooltip("Landing Assist: A station's landing pads gently pull a slow ship toward the middle of the pad, sideways only. You still fly the landing; the pull is weaker than the reaction drives and costs no power. Always on.")]
    public bool landingAssist = true;
    [Tooltip("Assist Height Km: How high above a pad the pull reaches, in km. Stations are drawn about 100 km across, so a pad is big.")]
    public float assistHeightKm = 10f;
    [Tooltip("Assist Radius Km: The radius of the pull at the pad itself, in km.")]
    public float assistRadiusKm = 3f;
    [Tooltip("Assist Flare: How much wider the pull gets for each unit of height. 0.5 means the radius grows by 0.5 km for each km up.")]
    public float assistFlare = 0.5f;
    [Tooltip("Assist Max Speed: Above this speed relative to the station the pad gives no help, in metres per second. Full help at half of it or less.")]
    public float assistMaxSpeed = 200f;
    [Tooltip("Assist Max G: The strongest the pull gets, in g. Keep it well under the reaction drive's push so the player can always overrule it.")]
    public float assistMaxG = 0.1f;
    [Tooltip("Assist Settle Seconds: About how long the pull takes to settle a sideways error. Shorter is stiffer.")]
    public float assistSettleSeconds = 60f;
    [Tooltip("Turn Rate Degrees Per Second")]
    public float turnRateDegreesPerSecond = 40f;
    [Tooltip("Invert Pitch")]
    public bool invertPitch = false;
    [Tooltip("Throttle Change Per Second")]
    public float throttleChangePerSecond = 0.5f;
    [Tooltip("Start Distance Au: Where the ship starts, in AU from Sol.")]
    public float startDistanceAu = 1f;

    [Header("Time")]
    [Tooltip("Time Rate Index: Index into the time-rate presets. 0 is 1:1 real time. Press , and . to change it in play.")]
    public int timeRateIndex = 0;

    [Header("Calendar")]
    [Tooltip("Start Year: The calendar year the game starts in. Star positions are catalogued for the year 2000, so for now this only changes the label.")]
    public int startYear = 2000;

    [Header("Assists")]
    [Tooltip("Assist Gain: How hard the pointing assist turns the ship. Higher is snappier.")]
    public float assistGain = 3f;
    [Tooltip("Auto Stop Speed Meters Per Second: The autopilot and the brake to target count the ship as stopped once its speed relative to the target falls below this, in metres per second.")]
    public float autoStopSpeedMetersPerSecond = 1f;

    [Tooltip("Max Gamma: A numeric ceiling on the Lorentz factor gamma, only there to keep the numbers sane. The real limit on speed is power: the shield's draw (see the Power section).")]
    public float maxGamma = 10000f;

    [Header("Factions")]
    [Tooltip("Faction Count: How many factions there are by the end of the horizon. Three exist at the start and the rest split off over time. Some may have died by then.")]
    public int factionCount = 24;
    [Tooltip("Faction Horizon Years: Years of galaxy time over which the later factions are born.")]
    public float factionHorizonYears = 1500f;
    [Tooltip("Faction Rival Start Ly: How far from Sol the two rival starting factions begin, in light-years.")]
    public float factionRivalStartLy = 12f;
    [Tooltip("Faction Split Share: A new faction starts with this fraction of its parent's strength.")]
    [Range(0.05f, 1f)] public float factionSplitShare = 0.3f;
    [Tooltip("Sol Faction Tilt: The Sol faction's strength is multiplied by this, so its territory is harder to take. 1 is no tilt.")]
    public float solFactionTilt = 1.15f;
    [Tooltip("Faction Death Chance: The chance that a faction dies out some time after it is born.")]
    [Range(0f, 1f)] public float factionDeathChance = 0.25f;
    [Tooltip("Contested Margin: A station is on a contested border (a war zone) when the leading faction's pull beats the runner-up's by less than this fraction.")]
    [Range(0.01f, 0.5f)] public float contestedMargin = 0.12f;
    [Tooltip("Max Price Effect: The most a faction's standing can move prices, as a fraction, reached at 0% and at 150% standing. 0.03 is three per cent.")]
    [Range(0f, 0.2f)] public float maxPriceEffect = 0.03f;
    [Tooltip("Test Subscribe All: A temporary test aid until subscriptions can be bought. When on, the player is subscribed to every news broadcaster and hears all news, not only big news.")]
    public bool testSubscribeAll = false;
    [Tooltip("Test Relation: A temporary test aid, in percentage points, added to the standing with every faction until missions exist. Standing starts at 50% (neutral) and is kept between 0% and 150%. Try -45 (hostile) and +100 (the top) to see the price effect.")]
    public float testRelation = 0f;

    [Header("Power")]
    [Tooltip("Reactor Watts: Reactor output when new, in watts.")]
    public double reactorWatts = 1e9;
    [Tooltip("Reactor Half Life Years: Half-life of the reactor fuel in years of ship time. 432.2 is americium-241.")]
    public double reactorHalfLifeYears = 432.2;
    [Tooltip("Life Support Watts: Power life support needs. If the reactor's output falls below this, the run is over. 20% of the starting output gives about 1,000 years.")]
    public double lifeSupportWatts = 2e8;
    [Tooltip("Systems Watts: Power all the other ship systems draw together.")]
    public double systemsWatts = 5e7;
    [Tooltip("Capacitor Rating Watts: The most power the emergency capacitor can deliver at once.")]
    public double capacitorRatingWatts = 3e9;
    [Tooltip("Capacitor Seconds At Rating: How long the capacitor could carry a draw at its full rating. Its energy is the rating times this.")]
    public double capacitorSecondsAtRating = 86400.0;
    [Tooltip("Shield Area Square Metres: Area of the front face of the shield.")]
    public double shieldAreaSquareMetres = 10.0;
    [Tooltip("Shield Draw Fraction: The fraction of the impact power the shield draws from the ship. A placeholder to tune: higher means power limits speed sooner.")]
    public double shieldDrawFraction = 0.002;
    [Tooltip("Reaction Drive Watts: What the reaction drives draw at full push, in watts. They draw only while firing, in proportion to the push. A placeholder to tune.")]
    public double reactionDriveWatts = 2e8;
    [Tooltip("Autopilot Power Margin: The autopilot plans its top speed at this fraction of what the reactor can sustain, so it never plans an overdraw.")]
    [Range(0.1f, 1f)] public float autopilotPowerMargin = 0.9f;

    [Header("Autopilot")]
    [Tooltip("Autopilot Throttle: The throttle the autopilot uses for its long burns, 0 to 1. The brake burn is set from where the ship really is, so it can go higher.")]
    [Range(0.1f, 1f)] public float autopilotThrottle = 0.6f;
    [Tooltip("Autopilot Top Rate: The fastest time-rate preset the autopilot may use while a burn is locked in. 8 is the top one (1 s = 1 year). The player's time keys can hold it lower.")]
    public int autopilotTopRate = 8;
    [Tooltip("Autopilot Min Real Seconds: The autopilot picks the fastest preset that still leaves at least this many real seconds of the burn, so it steps the rate down as the end of a burn nears.")]
    public float autopilotMinRealSeconds = 1.5f;
    [Tooltip("Autopilot Align Degrees: The loosest a turn may be left, in degrees. A turn counts as finished, and the burn is locked in, when the nose is this close to the wanted direction. Short trips use this. Longer ones aim more finely, as Autopilot Aim Miss Km says.")]
    public float autopilotAlignDegrees = 0.001f;
    [Tooltip("Autopilot Aim Miss Km: How far the aim may put the ship off line at the far end of a burn, in kilometres. A small angle error costs distance times angle, so the turn before a burn is finished when the nose is within this divided by the trip distance, never looser than Autopilot Align Degrees. Smaller lands closer on the first leg and takes a moment longer to line up. Zero uses Autopilot Align Degrees alone.")]
    public float autopilotAimMissKm = 500f;
    [Tooltip("Autopilot Max Turn Seconds: A turn that has not settled within this many seconds is accepted as it is, so a turn can never hang the autopilot.")]
    public float autopilotMaxTurnSeconds = 20f;
    [Tooltip("Autopilot Opening Stop Meters Per Second: Before the main leg the autopilot does not bother to stop a ship moving slower than this, in metres per second.")]
    public float autopilotOpeningStopMetersPerSecond = 100f;
    [Tooltip("Autopilot Min Burn Seconds: The shortest burn the autopilot plans for a small correction, in seconds of ship time.")]
    public float autopilotMinBurnSeconds = 2f;
    [Tooltip("Real Time When Autopilot Ends: When the autopilot finishes, drop the time rate back to real time (1:1).")]
    public bool realTimeWhenAutopilotEnds = true;
    [Tooltip("Star Standoff Au: When the target is a star, the autopilot stops this many AU outside its surface (not its centre, which for a giant is inside the star).")]
    public float starStandoffAu = 1f;

    [Header("Trading")]
    [Tooltip("Starting Credits")]
    public float startingCredits = 1000f;
    [Tooltip("Hold Capacity")]
    public int holdCapacity = 100;
    [Tooltip("Station Stock Per Hold: A station's normal stock of a good is about this many times the hold size. Producers hold more and consumers less.")]
    public float stationStockPerHold = 10f;
    [Tooltip("Stock Half Life Years: How long it takes half of the effect of a trade on a station's stock to fade, in years of the station's own clock.")]
    public float stockHalfLifeYears = 5f;
    [Tooltip("Price Impact: How strongly a station's stock moves its price. Price is multiplied by (stock / normal stock) to the power minus this. 0 turns it off.")]
    public float priceImpact = 0.5f;

    [Header("Stations")]
    [Tooltip("Station List Range Ly: Stations join the target list (the [ and ] keys) when the ship is within this many light-years of them.")]
    public float stationListRangeLy = 1f;
    [Tooltip("Settlement Speed C: Settlement spreads out from Sol at this fraction of the speed of light, so a station d light-years away is founded about d / this years into the game. 0.1 is 10 years per light-year.")]
    public float settlementSpeedC = 0.1f;
    [Tooltip("Shipyard Chance: The chance that a generated station is a shipyard. 0.01 is one in a hundred.")]
    public float shipyardChance = 0.01f;
    [Tooltip("Trade Range Km: A trade request is refused, and the trade menu greyed out, unless the ship is within this many kilometres of the station. The autopilot's station standoff follows it.")]
    public float tradeRangeKm = 11000f;
    [Tooltip("Autopilot Standoff Fraction: The autopilot aims to stop at a station at this fraction of Trade Range Km. It only counts as arrived once it is inside Trade Range Km, and trims in closer if it stops outside it.")]
    [Range(0.1f, 1f)]
    public float autopilotStandoffFraction = 0.9f;

    /// <summary>How far from a station the autopilot stops, in kilometres. It is set from the trade range, not the other way round.</summary>
    public double StationStandoffKm { get { return tradeRangeKm * autopilotStandoffFraction; } }

    public ShipState Ship { get; private set; }
    public StarCatalogue Stars { get; private set; }
    public StationCatalogue Stations { get; private set; }
    public float Throttle { get; private set; }
    public double AccelerationG { get; private set; }
    /// <summary>How hard the reaction drives are firing now, 0 to 1.</summary>
    public float ReactionLevel { get; private set; }
    /// <summary>The reaction drives' acceleration now, in g.</summary>
    public double ReactionAccelerationG { get { return ReactionLevel * reactionDriveG; } }
    public PointAssist Assist { get; private set; }
    /// <summary>Angle between the nose and the assist target in degrees, or -1 when no assist is active.</summary>
    public double AssistAngleDegrees { get; private set; }

    /// <summary>Index of the targeted star in the catalogue, or -1.</summary>
    public int TargetIndex { get; private set; }
    /// <summary>Index of the targeted station, or -1. Only one of the star and station targets is set at a time.</summary>
    public int TargetStationIndex { get; private set; }
    public bool HasTarget { get { return Stars != null && (TargetStationIndex >= 0 || (TargetIndex >= 0 && TargetIndex < Stars.Count)); } }
    public bool TargetIsStation { get { return TargetStationIndex >= 0; } }
    /// <summary>The target as a moving point. For a station this is a point carried along with its host star.</summary>
    public Star Target { get { return TargetStationIndex >= 0 ? Stations.Body(TargetStationIndex) : Stars[TargetIndex]; } }
    public string TargetName { get { return TargetStationIndex >= 0 ? Stations[TargetStationIndex].Name : StarName(TargetIndex); } }

    /// <summary>True while the go-to autopilot is flying the ship.</summary>
    public bool AutopilotOn { get; private set; }
    /// <summary>True when the director is only braking to rest relative to the target (H), not flying a trip to it (N).</summary>
    public bool AutopilotStopOnly { get; private set; }
    /// <summary>What the autopilot is doing right now: TURNING, BURNING, BRAKING or HOLDING.</summary>
    public string AutopilotPhase { get; private set; }
    /// <summary>How many seconds of ship time pass per real second right now. Lower than the chosen time rate when the autopilot is slowing the clock.</summary>
    public double ShipSecondsPerSecond { get; private set; }
    /// <summary>Ship time until the autopilot expects to arrive, in years. Zero when it is not flying.</summary>
    public double AutopilotShipYearsLeft { get { return _director == null || Ship == null ? 0.0 : Math.Max(0.0, _director.EtaProperTime - Ship.ProperTime); } }
    /// <summary>The target's own clock at the expected arrival, in years. Zero when the autopilot is not flying.</summary>
    public double AutopilotArrivalLocalYears { get { return _director == null || !HasTarget ? 0.0 : StarClock.Reading(Target, _director.EtaGalaxyTime, Target.PositionAt(_director.EtaGalaxyTime)); } }
    /// <summary>Galaxy years until the expected arrival. Zero when the autopilot is not flying.</summary>
    public double AutopilotGalaxyYearsLeft { get { return _director == null || Ship == null ? 0.0 : Math.Max(0.0, _director.EtaGalaxyTime - Ship.Time); } }

    public string StatusMessage { get; private set; }
    public float StatusUntil { get; private set; }

    public double ShipYearsPerSecond { get { return TimeRates.All[timeRateIndex].SecondsPerSecond / Units.SecondsPerYear; } }
    public string TimeRateLabel { get { return TimeRates.All[timeRateIndex].Label; } }

    private static readonly Vec4 GalaxyFrame = new Vec4(1.0, 0.0, 0.0, 0.0);

    private void Awake()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
        }

        LoadStars();
        ResetShip();
    }

    private void LoadStars()
    {
        TextAsset asset = starData;
#if UNITY_EDITOR
        if (asset == null)
            asset = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/stars.bytes");
#endif
        if (asset == null)
        {
            Debug.LogError("ShipController: no star data. Assign stars.bytes to the Star Data field.");
            return;
        }
        Stars = StarCatalogue.Load(asset.bytes);

        // Goods and economies come from text files, so they can be changed or added to without touching code.
        try { GoodsCatalog.LoadFolder(Application.streamingAssetsPath); }
        catch (System.Exception e)
        {
            Debug.LogError("ShipController: could not load goods from " + Application.streamingAssetsPath + ". " + e.Message);
            return;
        }
        foreach (string problem in GoodsCatalog.Problems) Debug.LogWarning("Goods data: " + problem);

        // Hails and the terms factions call the player by are text files too. A bad value is reported and filled in, never dropped.
        HailFiles = HailCatalog.LoadFolder(Application.streamingAssetsPath);
        foreach (string problem in HailFiles.Problems) Debug.LogWarning("Hail data: " + problem);
        var termProblems = new System.Collections.Generic.List<string>();
        _addressTerms = AddressTerms.LoadFolder(Application.streamingAssetsPath, termProblems);
        foreach (string problem in termProblems) Debug.LogWarning("Faction data: " + problem);

        // News comes from broadcasters, so they are read first and the news files are checked against them.
        Broadcasters = BroadcasterCatalog.LoadFolder(Application.streamingAssetsPath);
        foreach (string problem in Broadcasters.Problems) Debug.LogWarning("Broadcaster data: " + problem);
        NewsFiles = NewsCatalog.LoadFolder(Application.streamingAssetsPath, Broadcasters);
        foreach (string problem in NewsFiles.Problems) Debug.LogWarning("News data: " + problem);

        // The comms menu's lines. If none can be read, the built-in menu is used, so comms always works.
        CommsFiles = CommsCatalog.LoadFolder(Application.streamingAssetsPath);
        foreach (string problem in CommsFiles.Problems) Debug.LogWarning("Comms data: " + problem);

        Market.WorldSeed = universeSeed;
        Stations = StationCatalogue.CreateWithProceduralStations(Stars, settlementSpeedC, shipyardChance);
        _known.Clear();

        var fs = new FactionSettings
        {
            FactionCount = factionCount,
            HorizonYears = factionHorizonYears,
            RivalStartLy = factionRivalStartLy,
            SettlementSpeedC = settlementSpeedC,
            SplitShare = factionSplitShare,
            SolTilt = solFactionTilt,
            DeathChance = factionDeathChance,
            ContestedMargin = contestedMargin
        };
        int procyon;
        bool hasProcyon = Stars.TryFindByName("Procyon", out procyon);   // the second faction starts here, when the catalogue has it
        Factions = new FactionMap(universeSeed, Stars[StarCatalogue.SolIndex].Position, fs,
            hasProcyon ? Stars[procyon].Position : (Vec3?)null, "Procyon");
        Ownership = new StationOwnership(Factions, Stars, Stations);
    }

    public CargoHold Hold { get; private set; }
    public StationInventory Inventory { get; private set; }
    public PowerSystem Power { get; private set; }
    public FactionMap Factions { get; private set; }
    public StationOwnership Ownership { get; private set; }
    public FactionRelations Relations { get; private set; }

    /// <summary>Every hail in the game, read from the Hails folders.</summary>
    public HailCatalog HailFiles { get; private set; }
    /// <summary>Every message that has reached the ship, newest first. Hails for now.</summary>
    public MessageLog Messages { get; private set; }
    private HailWatcher _hails;
    private AddressTerms _addressTerms;
    private PingNotices _pingNotices;

    /// <summary>The lines of the comms menu, read from the Comms folders.</summary>
    public CommsCatalog CommsFiles { get; private set; }

    /// <summary>The faction that owns a station at a galaxy time, or -1.</summary>
    public int OwnerOf(int station, double galaxyYears) { return OwnerAt(station, galaxyYears); }

    /// <summary>What a station's faction calls the player at a galaxy time: the {you} placeholder.</summary>
    public string AddressTermFor(int station, double galaxyYears)
    {
        int owner = OwnerAt(station, galaxyYears);
        uint seed = Market.Hash((uint)(station * 2654435761u) ^ (uint)(long)System.Math.Floor(galaxyYears * 365.25));
        return _addressTerms != null ? _addressTerms.For(StandingWith(owner), seed, FactionNameAt(station, galaxyYears)) : AddressTerms.FallbackTerm;
    }

    /// <summary>The name of the faction that owns a station at a galaxy time, or empty.</summary>
    public string FactionNameOf(int station, double galaxyYears) { return FactionNameAt(station, galaxyYears); }

    /// <summary>Every news broadcaster and every news item, read from their folders.</summary>
    public BroadcasterCatalog Broadcasters { get; private set; }
    public NewsCatalog NewsFiles { get; private set; }
    private NewsWatcher _news;

    // What the news watcher needs to know about the world. All the news logic is in Core; this only answers its questions.
    private NewsContext MakeNewsContext()
    {
        return new NewsContext
        {
            StationName = st => Stations[st].Name,
            StarName = st => this.StarName(Stations[st].HostIndex),
            EconomyId = st => Market.EconomyDefOf(st).Id,
            FactionName = FactionNameAt,
            IsFoundingOwner = (st, t) => Ownership == null || Ownership.OwnerOf(st, t) == Ownership.FoundingFaction(st),
            IsSubscribed = id => testSubscribeAll,
            FormatDate = years =>
            {
                CalendarDate d = GameCalendar.FromYears(years, startYear);
                return d.Year.ToString("D4") + ":" + d.Month.ToString("D2") + ":" + d.Day.ToString("D2");
            }
        };
    }

    private int OwnerAt(int station, double galaxyYears) { return Ownership != null ? Ownership.OwnerOf(station, galaxyYears) : -1; }

    private string FactionNameAt(int station, double galaxyYears)
    {
        int owner = OwnerAt(station, galaxyYears);
        return owner >= 0 && Factions != null ? Factions[owner].Name : "";
    }

    // What the hail watcher needs to know about the world. All the hail logic is in Core; this only answers its questions.
    private HailContext MakeHailContext()
    {
        return new HailContext
        {
            StationName = st => Stations[st].Name,
            StarName = st => this.StarName(Stations[st].HostIndex),
            EconomyId = st => Market.EconomyDefOf(st).Id,
            FactionName = FactionNameAt,
            Standing = (st, t) => StandingWith(OwnerAt(st, t)),
            IsWarZone = (st, t) => Ownership != null && Ownership.IsWarZone(st, t),
            AddressTerm = (st, t, seed) => _addressTerms != null
                ? _addressTerms.For(StandingWith(OwnerAt(st, t)), seed, FactionNameAt(st, t))
                : AddressTerms.FallbackTerm,
            AdvertGood = (st, seed) =>
            {
                Good[] goods = Market.TradedGoods(st);
                return goods.Length > 0 ? goods[(int)(seed % (uint)goods.Length)].Name.ToLowerInvariant() : "goods";
            },
            StandoffKm = tradeRangeKm * autopilotStandoffFraction
        };
    }

    /// <summary>
    /// The player's standing with a faction in per cent, including the temporary test value, kept between 0% and 150%. A
    /// placeholder until missions exist: standing already moves prices (see FactionRelations), but nothing in play changes it
    /// yet, so only Test Relation moves it.
    /// </summary>
    public double StandingWith(int faction)
    {
        if (Relations == null || faction < 0) return FactionRelations.Neutral;
        return FactionRelations.Clamp(Relations.Get(faction) + testRelation);
    }
    private PowerState _lastPowerState;

    private PowerSettings PowerSettingsFromInspector()
    {
        return new PowerSettings
        {
            ReactorWatts = reactorWatts,
            HalfLifeYears = reactorHalfLifeYears,
            LifeSupportWatts = lifeSupportWatts,
            SystemsWatts = systemsWatts,
            CapacitorRatingWatts = capacitorRatingWatts,
            CapacitorSecondsAtRating = capacitorSecondsAtRating,
            ShieldAreaSquareMetres = shieldAreaSquareMetres,
            ShieldDrawFraction = shieldDrawFraction,
            ReactionDriveWatts = reactionDriveWatts,
            AtomsPerCm3 = GetComponent<ShieldEffect>() != null ? GetComponent<ShieldEffect>().atomsPerCm3 : 1.0
        };
    }

    // Step the power system and raise an alarm when its state gets worse.
    private void StepPower(double dTau, double reactionLevel = 0.0)
    {
        if (Power == null) return;
        Power.Step(dTau, Ship.Gamma, reactionLevel);
        if (Power.State != _lastPowerState)
        {
            if (Power.State == PowerState.CapacitorDraw)
                SetStatus("POWER ALARM: the shield is drawing more than the reactor makes. The emergency capacitor is covering it. Slow down.", 9f);
            else if (Power.State == PowerState.SafeMode)
                SetStatus("SAFE MODE: the emergency capacitor cannot cover the overdraw.", 9f);
            else if (Power.State == PowerState.Dead)
                SetStatus("LIFE SUPPORT FAILED: the reactor's output has fallen below what life support needs.", 30f);
            else if (_lastPowerState != PowerState.Normal)
                SetStatus("Power normal: the reactor covers the load again.");
            _lastPowerState = Power.State;
        }
    }

    public void ResetShip()
    {
        Power = new PowerSystem(PowerSettingsFromInspector());
        Relations = new FactionRelations(maxPriceEffect);
        _lastPowerState = PowerState.Normal;
        Hold = new CargoHold(startingCredits, holdCapacity);
        Inventory = new StationInventory(holdCapacity, stationStockPerHold, stockHalfLifeYears, priceImpact);
        _known.Clear();
        Messages = new MessageLog();
        _hails = HailFiles != null ? new HailWatcher(HailFiles, Messages, MakeHailContext()) : null;
        _news = NewsFiles != null && Broadcasters != null ? new NewsWatcher(NewsFiles, Broadcasters, Messages, MakeNewsContext()) : null;
        _pingNotices = new PingNotices(Messages) { StationName = st => Stations[st].Name };
        Ship = new ShipState(new Vec3(startDistanceAu * Units.AuInLightYears, 0.0, 0.0), 0.0, Vec3.Zero);
        FaceEarthStation();
        Throttle = 0f;
        AccelerationG = 0.0;
        Assist = PointAssist.Off;
        AssistAngleDegrees = -1.0;
        TargetIndex = -1;
        TargetStationIndex = -1;
        AutopilotOn = false;
        AutopilotStopOnly = false;
        AutopilotPhase = null;
        _director = null;
    }

    // At the start the nose points at the Earth station, so there is something in view to judge distance and direction by.
    private void FaceEarthStation()
    {
        int earth = StationCatalogue.EarthStationIndex;
        if (Stations == null || Stations.Count <= earth) return;
        Ship.FaceAtRest(Stations.Body(earth).Position - Ship.Position);
    }

    public void SetStatus(string message) { SetStatus(message, 5f); }

    public void SetStatus(string message, float seconds)
    {
        StatusMessage = message;
        StatusUntil = Time.time + seconds;
    }

    // ---------------- targeting ----------------

    /// <summary>The star's name for display. Every star has one, with a catalogue designation as the fallback.</summary>
    public string StarName(int index)
    {
        Star s = Stars[index];
        return s.Name != null ? s.Name : "HYG " + s.HygId;
    }

    public void SetTarget(int starIndex)
    {
        if (Stars == null || starIndex < 0 || starIndex >= Stars.Count) return;
        bool changed = TargetStationIndex >= 0 || starIndex != TargetIndex;
        if (changed && AutopilotOn) { StopAutopilot(); Throttle = 0f; AccelerationG = 0f; }
        TargetIndex = starIndex;
        TargetStationIndex = -1;
        int found = 0;
        if (Stations != null)
        {
            EnsureKnownStations();
            found = _known.LearnAtStar(Stations, starIndex, Ship);
        }
        if (changed) SetStatus("TARGET: " + StarName(starIndex) + (found > 0 ? "   (" + found + (found == 1 ? " station" : " stations") + " added to the Pings page)" : "   (no stations)"));
    }

    public void SetStationTarget(int stationIndex)
    {
        if (Stations == null || stationIndex < 0 || stationIndex >= Stations.Count) return;
        bool changed = stationIndex != TargetStationIndex;
        if (changed && AutopilotOn) { StopAutopilot(); Throttle = 0f; AccelerationG = 0f; }
        TargetStationIndex = stationIndex;
        TargetIndex = -1;
        if (changed) SetStatus("TARGET: " + Stations[stationIndex].Name);
    }

    public void ClearTarget()
    {
        if (!HasTarget) return;
        TargetIndex = -1;
        TargetStationIndex = -1;
        SetStatus("Target cleared.");
    }

    /// <summary>The stations within the list range of the ship, nearest first.</summary>
    public List<int> StationsInRange()
    {
        var found = new List<int>();
        if (Stations == null || Ship == null) return found;

        Stations.WithinRange(Ship, stationListRangeLy, found);
        var dist = new Dictionary<int, double>();
        foreach (int i in found) dist[i] = Stations.Distance(i, Ship);
        found.Sort((a, b) => dist[a].CompareTo(dist[b]));
        return found;
    }

    /// <summary>The nearest station, whatever the range. False if there are no stations.</summary>
    public bool NearestStation(out int index, out double distanceLy)
    {
        index = -1;
        distanceLy = double.MaxValue;
        if (Stations == null || Ship == null) return false;
        return Stations.Nearest(Ship, out index, out distanceLy);
    }

    // The stations the player has found out about, listed on the Pings page of the ship readout. The rules are in KnownStations.
    private readonly KnownStations _known = new KnownStations();
    private float _knownCheckTime = -1f;

    public IReadOnlyList<int> KnownStations { get { return _known.Indices; } }

    /// <summary>Remove a station from the comms list.</summary>
    public void ForgetStation(int stationIndex)
    {
        _known.Forget(stationIndex);
    }

    private void EnsureKnownStations()
    {
        if (_known.Ready) return;
        _known.Reset(Stations);
        _knownCheckTime = -1f;
    }

    private void UpdateKnownStations()
    {
        if (Stations == null || Ship == null) return;
        EnsureKnownStations();
        if (Time.unscaledTime - _knownCheckTime < 0.25f) return;
        _knownCheckTime = Time.unscaledTime;
        _known.Update(Stations, Ship, stationListRangeLy);
    }

    /// <summary>Ship speed relative to a station, in metres per second.</summary>
    public double StationRelativeSpeed(int stationIndex)
    {
        Vec4 reference = Targeting.FourVelocity(Stations.Body(stationIndex).Velocity);
        return Targeting.RelativeSpeed(Ship, reference) * Units.MetersPerSecondPerC;
    }

    /// <summary>True when the ship is close enough to a station to trade with it.</summary>
    public bool InTradeRange(int stationIndex)
    {
        double d = Targeting.Distance(Ship, Stations.Body(stationIndex));
        return d * Units.MetersPerLightYear / 1000.0 <= tradeRangeKm;
    }

    // The cycle list: the stations within the list range and every star, in order of distance from the ship. ] steps to the next
    // one farther and [ to the next one nearer, so after flying somewhere the stations beside you are the next entries either way.
    // A star is stored as its index, a station as -1 - its index.
    private void CycleTarget(int direction)
    {
        if (Stars == null || Ship == null) return;

        int currentCode = 0;
        double currentDistance = 0.0;
        bool hasCurrent = HasTarget;
        if (hasCurrent)
        {
            currentCode = TargetStationIndex >= 0 ? -1 - TargetStationIndex : TargetIndex;
            currentDistance = TargetStationIndex >= 0 ? Stations.Distance(TargetStationIndex, Ship) : Targeting.Distance(Ship, Stars[TargetIndex]);
        }

        // One pass over the catalogue, keeping only the best candidate, so a press allocates nothing however many stars there are.
        var picker = new TargetPicker(hasCurrent, currentCode, currentDistance, direction);
        foreach (int s in StationsInRange()) picker.Offer(-1 - s, Stations.Distance(s, Ship));
        for (int i = 0; i < Stars.Count; i++) picker.Offer(i, Targeting.Distance(Ship, Stars[i]));

        int pick;
        if (!picker.TryGet(out pick)) return;
        if (pick < 0) SetStationTarget(-1 - pick); else SetTarget(pick);
    }

    // ---------------- assists ----------------

    /// <summary>
    /// The rest frame of the cosmic microwave background, as a four-velocity in the galaxy frame. The Sun moves at about
    /// 370 km/s relative to the CMB, toward RA 11h12m, Dec -7 degrees (the dipole), so the CMB moves the other way.
    /// </summary>
    public static readonly Vec4 CmbFrame = MakeCmbFrame();

    private static Vec4 MakeCmbFrame()
    {
        double beta = 369820.0 / Units.MetersPerSecondPerC;
        double ra = 167.942 * Math.PI / 180.0, dec = -6.944 * Math.PI / 180.0;
        Vec3 towardDipole = new Vec3(Math.Cos(dec) * Math.Cos(ra), Math.Cos(dec) * Math.Sin(ra), Math.Sin(dec));
        return Targeting.FourVelocity(towardDipole * (-beta));
    }

    /// <summary>What prograde and retrograde are measured against: the target if there is one, otherwise the CMB.</summary>
    public Vec4 MotionReference { get { return HasTarget ? Targeting.FourVelocity(Target.Velocity) : CmbFrame; } }

    /// <summary>The name of that reference, for the HUD.</summary>
    public string MotionReferenceName { get { return HasTarget ? TargetName : "CMB"; } }

    /// <summary>The name of the reference the pointing assist is using right now.</summary>
    public string PointingReferenceName { get { return MotionReferenceName; } }

    private FlightDirector _director;
    private int _autoRateCap;   // the player can hold the autopilot's time rate down with the time keys

    // Distance from the target star's centre at which the autopilot stops: its surface plus the standoff.
    private double StarStandoffLy()
    {
        double clearance = starStandoffAu * Units.AuInLightYears;
        if (TargetIsStation || !HasTarget) return clearance;
        Star star = Target;
        return Optics.StandoffFromSurface(star.AbsoluteMagnitude, star.ColourIndex, clearance);
    }

    private DirectorSettings AutopilotSettings()
    {
        return new DirectorSettings
        {
            FullAcceleration = maxAccelerationG * Units.OneG,
            Throttle = autopilotThrottle,
            StandoffLy = TargetIsStation ? StationStandoffKm * 1000.0 / Units.MetersPerLightYear : StarStandoffLy(),
            ArrivalLy = TargetIsStation ? tradeRangeKm * 1000.0 / Units.MetersPerLightYear : 0.0,
            StopSpeed = autoStopSpeedMetersPerSecond / Units.MetersPerSecondPerC,
            OpeningStopSpeed = autopilotOpeningStopMetersPerSecond / Units.MetersPerSecondPerC,
            TurnRadiansPerSecond = turnRateDegreesPerSecond * Math.PI / 180.0,
            TurnGain = assistGain,
            AlignRadians = autopilotAlignDegrees * Math.PI / 180.0,
            AimMissLy = autopilotAimMissKm * 1000.0 / Units.MetersPerLightYear,
            MaxGamma = Math.Max(1.5, Math.Min(maxGamma, Power.SustainableGamma(maxGamma) * autopilotPowerMargin)),
            MinBurnSeconds = autopilotMinBurnSeconds,
            MaxTurnSeconds = autopilotMaxTurnSeconds
        };
    }

    // The time-rate preset for a locked-in burn: the fastest one that still leaves at least a second or two of real time before
    // the burn ends. So it jumps to the fastest rate for a long burn and steps down through the presets as the end comes up.
    private int AutopilotRateIndex(double yearsLeft)
    {
        double seconds = yearsLeft * Units.SecondsPerYear;
        int best = 0;
        int top = Mathf.Clamp(autopilotTopRate, 0, TimeRates.All.Length - 1);
        for (int i = 0; i <= top; i++)
            if (TimeRates.All[i].SecondsPerSecond * autopilotMinRealSeconds <= seconds) best = i;
        return best;
    }

    private static string PhaseText(DirectorPhase p)
    {
        switch (p)
        {
            case DirectorPhase.StopTurn: return "TURNING TO STOP";
            case DirectorPhase.StopBurn: return "STOPPING (locked in)";
            case DirectorPhase.AimTurn: return "AIMING AT TARGET";
            case DirectorPhase.AccelBurn: return "BURNING (locked in)";
            case DirectorPhase.Cruise: return "CRUISING (locked in)";
            case DirectorPhase.FlipTurn: return "FLIPPING";
            case DirectorPhase.BrakeBurn: return "BRAKING (locked in)";
            case DirectorPhase.FaceTurn: return "TURNING TO FACE TARGET";
            default: return "HOLDING";
        }
    }

    // One frame of the autopilot. Turns run in real time so they can be watched. A locked-in burn or cruise runs at the fastest
    // time-rate preset the player could have picked, and that is the player's own time control, so the HUD agrees with it.
    private void RunAutopilot(float dt)
    {
        int index = _director.NeedsRealTime ? 0 : Mathf.Min(AutopilotRateIndex(_director.PhaseYearsLeft), _autoRateCap);
        timeRateIndex = index;
        double dTau = dt * ShipYearsPerSecond;

        double used = _director.Advance(Ship, Target, dTau);
        StepPower(used);
        Throttle = (float)_director.Throttle;
        AccelerationG = _director.Throttle * maxAccelerationG;
        ShipSecondsPerSecond = TimeRates.All[timeRateIndex].SecondsPerSecond;   // the preset itself, not a per-frame measurement that wobbles when a burn ends mid-frame
        AutopilotPhase = PhaseText(_director.Phase);

        if (_director.Announcement != null)
        {
            SetStatus(_director.Announcement, 9f);
            _director.Announcement = null;
        }
        if (_director.Finished) FinishAutopilot();
    }

    private void FinishAutopilot()
    {
        bool arrived = _director.Phase == DirectorPhase.Done;
        bool stopOnly = AutopilotStopOnly;
        string name = TargetName;
        bool contact = arrived && !stopOnly && TargetIsStation && InTradeRange(TargetStationIndex);
        double dist = Targeting.Distance(Ship, Target);
        double rel = Targeting.RelativeSpeed(Ship, Targeting.FourVelocity(Target.Velocity)) * Units.MetersPerSecondPerC / 1000.0;
        StopAutopilot();
        Assist = PointAssist.Off;
        Throttle = 0f;
        AccelerationG = 0f;
        AssistAngleDegrees = -1.0;
        if (realTimeWhenAutopilotEnds) timeRateIndex = 0;
        if (stopOnly)
        {
            if (arrived) SetStatus("AT REST relative to " + name + ". Ready for local flight.");
            else SetStatus("Brake finished, not quite at rest. " + name + ": " + NumberFormat.Plain(rel, 4) + " km/s relative.");
        }
        else if (arrived) SetStatus(contact ? "ARRIVED at " + name + ". In trade range." : "ARRIVED: at rest near " + name + ".");
        else SetStatus("Autopilot finished, not quite at rest. " + name + ": " + FlightHud.Distance(dist) + " away, " + NumberFormat.Plain(rel, 4) + " km/s relative.");
    }

    private void StopAutopilot()
    {
        if (AutopilotOn && realTimeWhenAutopilotEnds) timeRateIndex = 0;
        AutopilotOn = false;
        AutopilotStopOnly = false;
        AutopilotPhase = null;
        _director = null;
        if (Assist == PointAssist.Target) Assist = PointAssist.Off;
    }

    private static string Fmt(double years)
    {
        double sec = years * Units.SecondsPerYear;
        if (sec < 120.0) return NumberFormat.Plain(sec, 3) + " s";
        if (sec < 7200.0) return NumberFormat.Plain(sec / 60.0, 3) + " min";
        if (sec < 172800.0) return NumberFormat.Plain(sec / 3600.0, 3) + " hours";
        return NumberFormat.Plain(sec / 86400.0, 3) + " days";
    }

    // Hails and news are checked after the ship has moved this frame, so the watchers see the whole path it took.
    private void LateUpdate()
    {
        if (Ship == null || Stations == null) return;
        if (_hails != null) _hails.Update(Ship, Stations);
        if (_news != null) _news.Update(Ship, Stations);
        if (_pingNotices != null) _pingNotices.Update(Ship, Stations, KnownStations);
    }

    private void Update()
    {
        if (Ship == null) return;

        if (AutopilotOn)
        {
            // The player's time keys hold the autopilot's rate down, or let it go faster again.
            if (ShipInput.Pressed(Ctl.TimeSlower)) _autoRateCap = Mathf.Max(0, Mathf.Min(_autoRateCap, timeRateIndex) - 1);
            if (ShipInput.Pressed(Ctl.TimeFaster)) _autoRateCap = Mathf.Min(Mathf.Clamp(autopilotTopRate, 0, TimeRates.All.Length - 1), _autoRateCap + 1);
        }
        else
        {
            if (ShipInput.Pressed(Ctl.TimeFaster)) timeRateIndex++;
            if (ShipInput.Pressed(Ctl.TimeSlower)) timeRateIndex--;
        }
        timeRateIndex = Mathf.Clamp(timeRateIndex, 0, TimeRates.All.Length - 1);

        UpdateKnownStations();

        if (ShipInput.Pressed(Ctl.TargetNext)) CycleTarget(1);
        if (ShipInput.Pressed(Ctl.TargetPrevious)) CycleTarget(-1);
        if (ShipInput.Pressed(Ctl.TargetClear)) ClearTarget();

        float dt = Time.deltaTime;
        double timeScale = ShipYearsPerSecond;
        double dTau = dt * timeScale;

        // ---- assist toggles; manual turning or throttle takes the controls back ----
        bool manualTurn = ShipInput.Held(Ctl.PitchDown) || ShipInput.Held(Ctl.PitchUp)
                       || ShipInput.Held(Ctl.YawLeft) || ShipInput.Held(Ctl.YawRight)
                       || ShipInput.Held(Ctl.RollLeft) || ShipInput.Held(Ctl.RollRight);
        bool manualThrottle = ShipInput.Held(Ctl.ThrottleUp) || ShipInput.Held(Ctl.ThrottleDown)
                           || ShipInput.Pressed(Ctl.ThrottleZero);
        bool manualReaction = ShipInput.Held(Ctl.ReactionForward) || ShipInput.Held(Ctl.ReactionBack)
                           || ShipInput.Held(Ctl.ReactionLeft) || ShipInput.Held(Ctl.ReactionRight)
                           || ShipInput.Held(Ctl.ReactionUp) || ShipInput.Held(Ctl.ReactionDown);
        ReactionLevel = 0f;

        if (ShipInput.Pressed(Ctl.PointPrograde))
        {
            StopAutopilot();
            Assist = Assist == PointAssist.Prograde ? PointAssist.Off : PointAssist.Prograde;
        }
        if (ShipInput.Pressed(Ctl.PointRetrograde))
        {
            StopAutopilot();
            Assist = Assist == PointAssist.Retrograde ? PointAssist.Off : PointAssist.Retrograde;
        }
        if (AutopilotOn && !HasTarget)
        {
            StopAutopilot(); Throttle = 0f;
            SetStatus("Autopilot cancelled: the target was cleared.");
        }
        if (manualTurn)
        {
            if (AutopilotOn) SetStatus("Autopilot cancelled: you used a turn key.");
            else if (Assist != PointAssist.Off) SetStatus("Pointing assist off: you used a turn key.");
            StopAutopilot();
            Assist = PointAssist.Off;
        }
        if (manualThrottle && AutopilotOn)
        {
            SetStatus("Autopilot cancelled: you used the throttle.");
            StopAutopilot();
        }
        if (manualReaction && AutopilotOn)
        {
            SetStatus("Autopilot cancelled: you used the reaction drives.");
            StopAutopilot();
        }
        if (Assist == PointAssist.Target && !AutopilotOn) Assist = PointAssist.Off;

        ShipSecondsPerSecond = dt > 0f ? (dTau * Units.SecondsPerYear) / dt : 0.0;
        AssistAngleDegrees = -1.0;
        if (AutopilotOn && _director != null) { RunAutopilot(dt); return; }

        // ---- where the assist wants the nose to point ----
        Vec3 target = Vec3.Zero;
        double angleDeg = 0.0;
        bool haveTarget = false;
        AssistAngleDegrees = -1.0;
        if (Assist != PointAssist.Off)
        {
            haveTarget = TryAssistTarget(out target, out angleDeg);
            if (haveTarget) AssistAngleDegrees = angleDeg;
        }

        // Throttle is a level that stays where you leave it.
        if (ShipInput.Held(Ctl.ThrottleUp)) Throttle += throttleChangePerSecond * dt;
        if (ShipInput.Held(Ctl.ThrottleDown)) Throttle -= throttleChangePerSecond * dt;
        if (ShipInput.Pressed(Ctl.ThrottleZero)) Throttle = 0f;
        Throttle = Mathf.Clamp(Throttle, allowReverseThrust ? -1f : 0f, 1f);

        // ---- rotation: manual keys, or the pointing assist ----
        // Turn rates are felt per real second, so convert to radians per year of ship time.
        Vec3 omega = Vec3.Zero;
        if (manualTurn)
        {
            double rate = (turnRateDegreesPerSecond * Mathf.Deg2Rad) / timeScale;
            float pitch = ShipInput.Axis(Ctl.PitchDown, Ctl.PitchUp) * (invertPitch ? -1f : 1f);
            float yaw = ShipInput.Axis(Ctl.YawRight, Ctl.YawLeft);
            float roll = ShipInput.Axis(Ctl.RollLeft, Ctl.RollRight);
            omega = new Vec3(pitch * rate, yaw * rate, -roll * rate);
        }
        else if (haveTarget)
        {
            // Turn about the axis that carries the nose (0, 0, -1) toward the target.
            double angle = angleDeg * Math.PI / 180.0;
            Vec3 axis = new Vec3(target.Y, -target.X, 0.0);
            double al = axis.Length;
            axis = al < 1e-9 ? new Vec3(0.0, 1.0, 0.0) : axis / al;
            double rateReal = Math.Min(turnRateDegreesPerSecond * Math.PI / 180.0, assistGain * angle);
            omega = axis * (rateReal / timeScale);
        }

        double accel = Throttle * maxAccelerationG * Units.OneG;
        float shownThrottle = Mathf.Abs(Throttle);

        // Numeric ceiling. Past this gamma the drive will not push the ship any faster (thrust that slows it is still allowed).
        // Without a limit the ship's state eventually overflows, and the clocks and the sky go to NaN. The real limit on speed is power.
        if (accel > 0.0 && Ship.Gamma >= maxGamma)
        {
            Vec3 gm = Ship.ToShipFrame(GalaxyFrame).Space;
            double gl = gm.Length;
            if (gl > 0.0 && gm.Z > 0.0)   // forward is -z, so this means the nose is pointing along the direction of travel
            {
                accel = 0.0;
                shownThrottle = 0f;
                SetStatus("DRIVE LIMITER: numeric ceiling reached (gamma " + NumberFormat.Plain(maxGamma, 4) + "). Flip and brake to slow down.");
            }
        }
        Vec3 thrust = new Vec3(0.0, 0.0, -accel);   // forward is -z

        // The reaction drives add their own push, in any direction. They are held-key engines: full push while a key is down.
        double reactionLevel;
        Vec3 push = ReactionDrive.Push(ShipInput.Axis(Ctl.ReactionBack, Ctl.ReactionForward),
                                       ShipInput.Axis(Ctl.ReactionLeft, Ctl.ReactionRight),
                                       ShipInput.Axis(Ctl.ReactionDown, Ctl.ReactionUp),
                                       reactionDriveG, out reactionLevel);
        if (reactionLevel > 0.0 && Ship.Gamma >= maxGamma)
        {
            // The same numeric ceiling as the main drive: nothing may push the ship faster along its way. Slowing it is still allowed.
            Vec3 along = Ship.ToShipFrame(GalaxyFrame).Space;
            if (push.Dot(along) < 0.0) { push = Vec3.Zero; reactionLevel = 0.0; }
        }
        ReactionLevel = (float)reactionLevel;

        Vec3 assist = LandingAssistThrust();
        AccelerationG = shownThrottle * maxAccelerationG;
        Ship.Step(thrust + push + assist, omega, dTau);
        StepPower(dTau, reactionLevel);
    }

    // ---------------- the landing assist ----------------

    private readonly LandingAssistSettings _assistSettings = new LandingAssistSettings();
    private readonly List<LandingPad> _pads = new List<LandingPad>();
    private SkyView _sky;

    /// <summary>How much of the landing assist's full pull is working now, 0 to 1. 0 when no pad is helping.</summary>
    public float AssistStrength { get; private set; }

    /// <summary>
    /// The pull of the nearest station's landing pads, as an acceleration in the ship's axes in the units the drive uses. Zero when
    /// the assist is off, no model is loaded, or the ship is too far, too fast or outside every pad's column. The pads come from
    /// the station models that are on show, and a station is a place the ship is slow beside, so Newtonian sums are enough here.
    /// </summary>
    private Vec3 LandingAssistThrust()
    {
        AssistStrength = 0f;
        if (!landingAssist || Stations == null) return Vec3.Zero;
        if (_sky == null) _sky = GetComponent<SkyView>();
        IPadSource source = _sky != null ? _sky.PadSource : null;
        if (source == null) return Vec3.Zero;

        int station; double distance;
        if (!Stations.Nearest(Ship, out station, out distance)) return Vec3.Zero;
        double metres = distance * Units.MetersPerLightYear;
        if (metres > 2000.0 * assistHeightKm + 100000.0) return Vec3.Zero;   // well outside any pad's reach
        if (!source.TryGetPads(station, _pads)) return Vec3.Zero;

        _assistSettings.ColumnHeightMetres = assistHeightKm * 1000.0;
        _assistSettings.BaseRadiusMetres = assistRadiusKm * 1000.0;
        _assistSettings.FlarePerMetre = assistFlare;
        _assistSettings.MaxSpeed = assistMaxSpeed;
        _assistSettings.MaxAccelerationG = assistMaxG;
        _assistSettings.SettleSeconds = assistSettleSeconds;

        Star body = Stations.Body(station);
        Vec3 shipFromStation = -Ship.VectorTo(body.Position, body.Velocity, Ship.Time) * Units.MetersPerLightYear;
        Vec3 velocity = (Ship.Velocity - body.Velocity) * Units.MetersPerSecondPerC;

        double strength;
        Vec3 pull = LandingAssist.PullFromPads(_pads, shipFromStation, velocity, _assistSettings, out strength);
        AssistStrength = (float)strength;
        if (strength <= 0.0) return Vec3.Zero;

        // Metres per second squared in the galaxy's axes to the drive's units in the ship's axes: g, then ly/yr^2.
        double toDrive = Units.OneG / Units.StandardGravity;
        return new Vec3(pull.Dot(Ship.Axis(0).Space), pull.Dot(Ship.Axis(1).Space), pull.Dot(Ship.Axis(2).Space)) * toDrive;
    }

    // ---------------- the autopilot, started from the Autopilot page of the comms window ----------------

    /// <summary>Fly the whole transfer to the target and stop beside it.</summary>
    public void StartAutopilot()
    {
        if (!HasTarget) { SetStatus("No target. Click a star or press T first."); return; }
        StopAutopilot();
        var director = new FlightDirector(AutopilotSettings());
        director.Begin(Ship, Target);
        if (director.Phase == DirectorPhase.Done) SetStatus("Already at rest next to " + TargetName + ".");
        else if (director.Phase == DirectorPhase.Failed) SetStatus(director.FailureReason ?? "The autopilot could not plan this flight.");
        else
        {
            _director = director;
            _autoRateCap = Mathf.Clamp(autopilotTopRate, 0, TimeRates.All.Length - 1);
            AutopilotOn = true;
            AutopilotPhase = PhaseText(director.Phase);
            Assist = PointAssist.Off;
            SetStatus("Target acquired, starting transfer.", 4f);
        }
    }

    /// <summary>Brake to rest relative to the target, without flying to it.</summary>
    public void StartBrakeToTarget()
    {
        if (!HasTarget) { SetStatus("No target. Click a star or press T first."); return; }
        StopAutopilot();
        var director = new FlightDirector(AutopilotSettings());
        director.Begin(Ship, Target, true);
        if (director.Phase == DirectorPhase.Done) SetStatus("Already at rest relative to " + TargetName + ".");
        else if (director.Phase == DirectorPhase.Failed) SetStatus(director.FailureReason ?? "The brake could not plan this stop.");
        else
        {
            _director = director;
            _autoRateCap = Mathf.Clamp(autopilotTopRate, 0, TimeRates.All.Length - 1);
            AutopilotOn = true;
            AutopilotStopOnly = true;
            AutopilotPhase = PhaseText(director.Phase);
            Assist = PointAssist.Off;
            SetStatus("Braking to rest relative to " + TargetName + ".", 4f);
        }
    }

    /// <summary>Switch the autopilot off, whichever it is doing.</summary>
    public void CancelAutopilot()
    {
        if (!AutopilotOn) { SetStatus("The autopilot is not running."); return; }
        StopAutopilot();
        Throttle = 0f;
        SetStatus("Autopilot cancelled.");
    }

    // The direction the assist wants, in ship axes, and how far the nose is from it.
    private bool TryAssistTarget(out Vec3 target, out double angleDeg)
    {
        target = Vec3.Zero;
        angleDeg = 0.0;

        if (Assist == PointAssist.Target)
        {
            return false;   // the autopilot follows its plan and does not use the pointing assist
        }
        else
        {
            // The reference's velocity as the ship sees it points opposite to where the ship is heading relative to it.
            Vec4 reference = MotionReference;
            Vec3 gm = Ship.ToShipFrame(reference).Space;
            double gl = gm.Length;
            if (gl < 1e-12) return false;   // no relative motion, so no prograde or retrograde

            Vec3 prograde = gm * (-1.0 / gl);
            target = Assist == PointAssist.Retrograde ? -prograde : prograde;
        }

        double cosA = Math.Max(-1.0, Math.Min(1.0, -target.Z));   // the nose is (0, 0, -1)
        angleDeg = Math.Acos(cosA) * 180.0 / Math.PI;
        return true;
    }
}
