using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TradingPlatform.BusinessLayer;
using TradingPlatform.BusinessLayer.Chart;

namespace VolaBubbles
{
    public class VolaBubbles : Indicator
    {
        private class TapeBubble
        {
            public long SpawnMs { get; set; }
            public double Price { get; set; }
            public double Delta { get; set; }
            public double Volume { get; set; }
        }

        private class HistoricalBubble
        {
            public DateTime TimeLeft { get; set; }
            public double Price { get; set; }
            public double Delta { get; set; }
            public double Volume { get; set; }
        }

        private class QuotePoint
        {
            public long SpawnMs { get; set; }
            public double Bid { get; set; }
            public double Ask { get; set; }
        }

        private class PriceLevelData
        {
            public double BuyVolume { get; set; }
            public double SellVolume { get; set; }
        }

        private struct DomLevel
        {
            public double Price;
            public double Size;
        }

        private class DomColumn
        {
            public long SpawnMs;
            public DomLevel[] Bids;
            public DomLevel[] Asks;
            public double MaxSize;
        }

        private class ProfileTrade
        {
            public long TimeMs;
            public double Price;
            public double Size;
        }

        // --- Paraméterek ---

        [InputParameter("Delta Threshold", 10)]
        public int DeltaThreshold = 2;

        [InputParameter("Price Step (0 = TickSize)", 11)]
        public double PriceStep = 0.25;

        [InputParameter("Tape Width (bars)", 20)]
        public int TapeWidthBars = 20;

        [InputParameter("Tape Speed (px/sec)", 21)]
        public int TapeSpeedPxPerSec = 20;

        [InputParameter("Bucket (ms)", 22)]
        public int BucketMs = 500;

        [InputParameter("Max Bubbles On Tape", 23)]
        public int MaxBubblesOnTape = 500;

        [InputParameter("Max Bubble Radius", 24)]
        public int MaxRadius = 50;

        [InputParameter("Show Historical Bubbles", 25)]
        public bool ShowHistoricalBubbles = false;

        [InputParameter("Max Historical Bubbles", 26)]
        public int MaxHistoricalBubbles = 300;

        [InputParameter("Hist. Bubble Backfill On Start", 27)]
        public bool HistoricalBubbleBackfill = true;

        [InputParameter("Hist. Bubble Lookback (min)", 28)]
        public int HistoricalBubbleLookbackMin = 60;

        [InputParameter("Historical Delta Threshold", 29)]
        public int HistoricalDeltaThreshold = 2;

        [InputParameter("Historical Positive Delta Color", 36)]
        public Color HistoricalPosColor = Color.FromArgb(120, Color.DarkGreen);

        [InputParameter("Historical Negative Delta Color", 37)]
        public Color HistoricalNegColor = Color.FromArgb(120, Color.DarkRed);

        [InputParameter("Show Volume Text", 30)]
        public bool ShowVolumeText = true;

        [InputParameter("Show Bid/Ask Lines", 31)]
        public bool ShowBidAskLines = true;

        [InputParameter("Positive Delta Color", 40)]
        public Color PosColor = Color.FromArgb(160, Color.Green);

        [InputParameter("Negative Delta Color", 41)]
        public Color NegColor = Color.FromArgb(160, Color.Red);

        [InputParameter("Volume Text Color", 42)]
        public Color VolumeTextColor = Color.White;

        [InputParameter("Bid Line Color", 43)]
        public Color BidLineColor = Color.FromArgb(230, Color.LimeGreen);

        [InputParameter("Ask Line Color", 44)]
        public Color AskLineColor = Color.FromArgb(230, Color.OrangeRed);

        [InputParameter("Show L2 Heatmap", 50)]
        public bool ShowHeatmap = false;

        [InputParameter("Heatmap Price Range (+/-)", 51)]
        public double HeatmapPriceRange = 10.0;

        [InputParameter("Heatmap Max Levels (cap)", 56)]
        public int HeatmapDepthLevels = 50;

        [InputParameter("Heatmap Sample (ms)", 52)]
        public int HeatmapSampleMs = 100;

        [InputParameter("Heatmap Decay (sec)", 53)]
        public int HeatmapDecaySec = 30;

        [InputParameter("Heatmap Gamma (0.1..2.0)", 54)]
        public double HeatmapGamma = 0.5;

        [InputParameter("Heatmap Min Alpha %", 55)]
        public int HeatmapMinAlphaPercent = 0;

        [InputParameter("Heatmap Opacity (0.0..1.0)", 57)]
        public double HeatmapOpacity = 0.7;

        [InputParameter("Show Open Order Indicator", 60)]
        public bool ShowOpenOrderIndicator = true;

        [InputParameter("Open Order Indicator Color", 61)]
        public Color OpenOrderIndicatorColor = Color.Red;

        [InputParameter("Open Order Blink Interval (ms)", 62)]
        public int OpenOrderBlinkIntervalMs = 1000;

        [InputParameter("Open Order Show Account Names", 63)]
        public bool OpenOrderShowAccountNames = true;

        [InputParameter("Show Volume Profile POC", 70)]
        public bool ShowVolumeProfilePoc = true;

        [InputParameter("VP Window (minutes)", 71)]
        public int VolumeProfileWindowMin = 30;

        [InputParameter("VP Rolling Window (false = Fixed)", 72)]
        public bool VolumeProfileRolling = true;

        [InputParameter("POC 1 Color", 73)]
        public Color Poc1Color = Color.Black;

        [InputParameter("POC 2 Color", 74)]
        public Color Poc2Color = Color.FromArgb(200, Color.Black);

        [InputParameter("POC 2 Min Distance (ticks)", 75)]
        public int Poc2MinDistanceTicks = 4;

        [InputParameter("Show POC Labels", 76)]
        public bool ShowPocLabels = true;

        [InputParameter("VP Backfill On Start", 77)]
        public bool VolumeProfileBackfill = true;

        [InputParameter("Show Market Profile", 78)]
        public bool ShowMarketProfile = false;

        [InputParameter("Market Profile Color", 79)]
        public Color MarketProfileColor = Color.FromArgb(140, 90, 120, 180);

        [InputParameter("Market Profile Opacity (0.0..1.0)", 80)]
        public double MarketProfileOpacity = 0.55;

        [InputParameter("Debug overlay", 90)]
        public bool ShowDebugOverlay = false;

        // --- MTF 3MA ---

        [InputParameter("Show MTF 3MA", 100)]
        public bool ShowMtf3Ma = true;

        [InputParameter("Source price", 101, variants: new object[]
        {
            "Close", PriceType.Close,
            "Open", PriceType.Open,
            "High", PriceType.High,
            "Low", PriceType.Low,
            "Typical", PriceType.Typical,
            "Median", PriceType.Median,
            "Weighted", PriceType.Weighted
        })]
        public PriceType SourcePrice = PriceType.Close;

        [InputParameter("MA1 period", 110, 1, 9999, 1, 0)]
        public int Ma1Period = 20;

        [InputParameter("MA1 mode", 111, variants: new object[]
        {
            "SMA", MaMode.SMA,
            "EMA", MaMode.EMA
        })]
        public MaMode Ma1Mode = MaMode.EMA;

        [InputParameter("MA1 color", 112)]
        public Color Ma1Color = Color.DodgerBlue;

        [InputParameter("MA2 period", 120, 1, 9999, 1, 0)]
        public int Ma2Period = 50;

        [InputParameter("MA2 mode", 121, variants: new object[]
        {
            "SMA", MaMode.SMA,
            "EMA", MaMode.EMA
        })]
        public MaMode Ma2Mode = MaMode.EMA;

        [InputParameter("MA2 color", 122)]
        public Color Ma2Color = Color.Goldenrod;

        [InputParameter("MA3 period", 130, 1, 9999, 1, 0)]
        public int Ma3Period = 100;

        [InputParameter("MA3 mode", 131, variants: new object[]
        {
            "SMA", MaMode.SMA,
            "EMA", MaMode.EMA
        })]
        public MaMode Ma3Mode = MaMode.SMA;

        [InputParameter("MA3 color", 132)]
        public Color Ma3Color = Color.MediumSeaGreen;

        [InputParameter("Cloud color", 140)]
        public Color CloudColor = Color.FromArgb(65, Color.DeepSkyBlue);

        [InputParameter("Fill between min/max period MAs", 141)]
        public bool FillMinMax = true;

        [InputParameter("MTF confirmation", 150)]
        public bool MtfConfirmation = false;

        [InputParameter("MTF timeframe", 151)]
        public Period MtfPeriod = Period.HOUR1;

        [InputParameter("MTF EMA1 period", 152, 1, 9999, 1, 0)]
        public int MtfEma1Period = 20;

        [InputParameter("MTF EMA2 period", 153, 1, 9999, 1, 0)]
        public int MtfEma2Period = 50;

        [InputParameter("MTF EMA1 color", 154)]
        public Color MtfEma1Color = Color.OrangeRed;

        [InputParameter("MTF EMA1 style", 155, variants: new object[]
        {
            "Solid", LineStyle.Solid,
            "Dash", LineStyle.Dash,
            "Dot", LineStyle.Dot,
            "DashDot", LineStyle.DashDot,
            "Points", LineStyle.Points,
            "StepLine", LineStyle.StepLine
        })]
        public LineStyle MtfEma1Style = LineStyle.Dash;

        [InputParameter("MTF EMA1 width", 156, 1, 10, 1, 0)]
        public int MtfEma1Width = 2;

        [InputParameter("MTF EMA2 color", 157)]
        public Color MtfEma2Color = Color.MediumOrchid;

        [InputParameter("MTF EMA2 style", 158, variants: new object[]
        {
            "Solid", LineStyle.Solid,
            "Dash", LineStyle.Dash,
            "Dot", LineStyle.Dot,
            "DashDot", LineStyle.DashDot,
            "Points", LineStyle.Points,
            "StepLine", LineStyle.StepLine
        })]
        public LineStyle MtfEma2Style = LineStyle.Dash;

        [InputParameter("MTF EMA2 width", 159, 1, 10, 1, 0)]
        public int MtfEma2Width = 2;

        [InputParameter("Show MTF Bias Tape", 170)]
        public bool ShowMtfBiasTape = true;

        [InputParameter("MTF Bias Tape height", 171, 2, 40, 1, 0)]
        public int MtfBiasTapeHeight = 8;

        [InputParameter("MTF Bias Tape long color", 172)]
        public Color MtfBiasTapeLongColor = Color.LimeGreen;

        [InputParameter("MTF Bias Tape short color", 173)]
        public Color MtfBiasTapeShortColor = Color.OrangeRed;

        [InputParameter("Show round levels", 180)]
        public bool ShowRoundLevels = true;

        [InputParameter("Level step", 181, 1, 100000, 1, 0)]
        public int LevelStep = 100;

        [InputParameter("Levels above/below", 182, 1, 50, 1, 0)]
        public int LevelsAboveBelow = 5;

        [InputParameter("Level color", 183)]
        public Color LevelColor = Color.Gray;

        [InputParameter("Level width", 184, 1, 10, 1, 0)]
        public int LevelWidth = 2;

        // Price Targets — kikapcsolva a UI-ból; PriceTargetsFeatureEnabled = true esetén aktiválható.
        private const bool PriceTargetsFeatureEnabled = false;

        private bool showPriceTargetsTicks;
        private Color priceTargetsLabelColor = Color.FromArgb(255, 128, 128, 128);
        private double positionRiskAmount = 100.0;
        private bool showPriceTargetsDirectionDebug;

        // --- Belső állapot ---

        private struct PriceTargetsInfo
        {
            public int SlTicks;
            public int TpTicks;
            public double EntryPrice;
            public bool IsValid;
        }

        private readonly object stateLock = new object();
        private readonly Dictionary<double, PriceLevelData> currentBucketVolumes = new Dictionary<double, PriceLevelData>();
        private readonly List<TapeBubble> tapeBubbles = new List<TapeBubble>();
        private readonly List<HistoricalBubble> historicalBubbles = new List<HistoricalBubble>();
        private readonly List<QuotePoint> quotePoints = new List<QuotePoint>();
        private readonly List<DomColumn> domColumns = new List<DomColumn>();
        private readonly Stopwatch clock = new Stopwatch();
        private long currentBucketStartMs;
        private long lastQuoteSampleMs;
        private long lastHeatmapSampleMs;
        private Timer tapeTimer;
        private const int QuoteSampleIntervalMs = 100;

        // Open Order indikátor állapota
        private volatile bool hasPendingLimitOrStopOrders;
        private volatile bool openOrderBlinkVisible = true;
        private volatile string[] accountsWithPendingOrders = Array.Empty<string>();
        private long lastOrderRefreshMs;
        private long lastBlinkToggleMs;
        private const int OrderRefreshIntervalMs = 500;

        // Volume Profile POC állapota
        private readonly List<ProfileTrade> profileTrades = new List<ProfileTrade>();
        private long profileWindowStartMs;
        private long lastPocComputeMs;
        private double pocPrice1;
        private double pocPrice2;
        private bool pocHasValue1;
        private bool pocHasValue2;
        private readonly Dictionary<double, double> profileVolumeByPrice = new Dictionary<double, double>();
        private double profileMaxVolume;
        private bool profileVolumeValid;
        private const int PocComputeIntervalMs = 250;

        private string lastPriceTargetsDebugSignature = string.Empty;

        private static readonly string[] DirectionDebugPropertyNames =
        {
            "ToolMode", "PriceTargetsMode", "BracketsMode",
            "Side", "PositionSide", "ToolSide", "Mode",
            "Direction", "ModeValue", "ShortMode", "IsLong", "IsShort",
            "TicksLeft", "TicksRight", "StopLoss", "TakeProfit", "OpenPrice", "EntryPrice"
        };

        private const BindingFlags DrawingMemberFlags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        private static readonly string[] DirectionDebugNameKeywords =
        {
            "Side", "Mode", "Direction", "Short", "Long", "Position", "Tool", "Bracket",
            "Target", "Operand", "Range", "Trade", "Tick"
        };

        private bool IsVolumeProfileActive => ShowVolumeProfilePoc || ShowMarketProfile;

        // Backfill: egy CancellationTokenSource amit OnClear/újra-OnInit megsemmisít,
        // hogy a háttérben futó history lekérés ne zavarja a friss állapotot.
        private CancellationTokenSource backfillCts;
        private bool backfillAttempted;

        // QT restart/workspace restore: OnInit gyakran Symbol nélkül fut.
        // A ténylegesen feliratkozott Symbol-t külön követjük, és lazy újra-attacholunk.
        private Symbol subscribedSymbol;
        private HistoricalData boundHistory;
        private HistoricalData hookedHistory;
        private Symbol recoveredSymbol;
        private HistoricalData recoveredHistory;
        private string debugRecoverInfo = "";
        private bool mtfInitAttempted;
        private long lastNewLastMs;
        private long lastSubscribeMs;
        private readonly object timerLock = new object();

        // Debug számlálók — váltáskor megmutatják, hol akad el a tape.
        private int debugInitCount;
        private int debugClearCount;
        private int debugUpdateCount;
        private int debugPaintCount;
        private int debugTimerCount;
        private int debugNewLastCount;
        private int debugNewLastAcceptedCount;
        private int debugNewLastRejectedCount;
        private int debugFlushCount;
        private int debugSpawnedTapeBubbles;
        private int debugPaintSkipCount;
        private string debugLastPaintSkip = "";
        private string debugLastError = "";
        private string debugLastLifecycle = "";
        private long debugLastFileLogMs;
        private readonly object debugLogLock = new object();
        private const string DebugLogPath = @"C:\Quantower\Logs\VolaBubbles-debug.log";

        // MTF 3MA állapot
        private Indicator ma1;
        private Indicator ma2;
        private Indicator ma3;
        private HistoricalData mtfHistory;
        private Indicator mtfEma1;
        private Indicator mtfEma2;
        private bool minMaxCloudActive;
        private int activeCloudLine1 = -1;
        private int activeCloudLine2 = -1;

        public VolaBubbles() : base()
        {
            Name = "VolaBubbles Tape";
            Description = "Order flow tape with optional MTF 3MA overlay";

            AddLineSeries("MA1", Ma1Color, 2, LineStyle.Solid);
            AddLineSeries("MA2", Ma2Color, 2, LineStyle.Solid);
            AddLineSeries("MA3", Ma3Color, 2, LineStyle.Solid);
            AddLineSeries("MTF EMA1", MtfEma1Color, MtfEma1Width, MtfEma1Style);
            AddLineSeries("MTF EMA2", MtfEma2Color, MtfEma2Width, MtfEma2Style);

            SeparateWindow = false;
            OnBackGround = false;
        }

        protected override void OnInit()
        {
            debugInitCount++;
            debugLastLifecycle = "OnInit";
            try
            {
                if (File.Exists(DebugLogPath) && new FileInfo(DebugLogPath).Length > 2_000_000)
                    File.WriteAllText(DebugLogPath, "");
            }
            catch { }
            DebugLog("OnInit begin symbol=" + SafeSymbolName() + " hist=" + SafeHistoryCount());

            // Chart megnyitás / instrumentumváltás: Quantower gyakran OnClear → OnInit,
            // de history betöltéskor előfordul OnClear OnInit nélkül. A timer-t
            // finally-ben mindig újraindítjuk, hogy egy init hiba se ölje meg a tape-et.
            try
            {
                ResetTapeRuntime(restartClock: true);
                boundHistory = this.HistoricalData;

                if (PriceTargetsFeatureEnabled)
                    SubscribeChartDrawings();

                EnsureRuntimeReady();
                UpdateShortName();
            }
            catch (Exception ex)
            {
                debugLastError = "OnInit: " + ex.Message;
                DebugLog(debugLastError);
            }
            finally
            {
                EnsureTapeTimer();
                DebugLog("OnInit end timer=" + (tapeTimer != null) + " sub=" + SafeSubscribedName() + " hist=" + SafeHistoryCount());
            }
        }

        protected override void OnUpdate(UpdateArgs args)
        {
            debugUpdateCount++;
            try { EnsureRuntimeReady(); }
            catch (Exception ex)
            {
                debugLastError = "OnUpdate: " + ex.Message;
            }

            try { UpdateMtf3Ma(); }
            catch { /* MTF hiba ne ölje meg a tape indikátort */ }
        }

        protected override void OnClear()
        {
            debugClearCount++;
            debugLastLifecycle = "OnClear";
            DebugLog("OnClear symbol=" + SafeSymbolName() + " hist=" + SafeHistoryCount() + " lasts=" + debugNewLastCount);

            // Instrumentumváltáskor / history újratöltéskor a Quantower sokszor OnClear-t hív
            // anélkül, hogy utána azonnal OnInit jönne. Itt csak leállítunk; a következő
            // OnUpdate/OnPaint/timer EnsureRuntimeReady újraélesíti, ha a chart még él.
            if (PriceTargetsFeatureEnabled)
            {
                try { UnsubscribeChartDrawings(); } catch { }
            }

            try { DisposeMtf3Ma(); } catch { }
            mtfInitAttempted = false;
            backfillAttempted = false;
            boundHistory = null;

            StopTapeTimer();

            var cts = backfillCts;
            backfillCts = null;
            try { cts?.Cancel(); } catch { }
            cts?.Dispose();

            UnhookHistoryEvents();
            UnsubscribeSymbolEvents();
            recoveredSymbol = null;
            recoveredHistory = null;
            debugRecoverInfo = "cleared";

            clock.Stop();

            lock (stateLock)
            {
                tapeBubbles.Clear();
                historicalBubbles.Clear();
                quotePoints.Clear();
                domColumns.Clear();
                currentBucketVolumes.Clear();
                profileTrades.Clear();
            }
        }

        private void ResetTapeRuntime(bool restartClock)
        {
            StopTapeTimer();

            var oldCts = backfillCts;
            backfillCts = null;
            try { oldCts?.Cancel(); } catch { }
            oldCts?.Dispose();

            try { DisposeMtf3Ma(); } catch { }

            if (restartClock)
                clock.Restart();
            else if (!clock.IsRunning)
                clock.Start();

            // FONTOS: az összes idő-mintavételi cursort a friss clock-hoz kell igazítani,
            // különben a clock.Restart() utáni "now (~0) - lastSample (régi nagy érték)"
            // mindig negatív lesz, és az AddQuotePoint / SampleDom soha nem ad új mintát.
            currentBucketStartMs = long.MinValue / 2;
            lastQuoteSampleMs = long.MinValue / 2;
            lastHeatmapSampleMs = long.MinValue / 2;
            lastOrderRefreshMs = long.MinValue / 2;
            lastBlinkToggleMs = long.MinValue / 2;

            openOrderBlinkVisible = true;
            hasPendingLimitOrStopOrders = false;
            accountsWithPendingOrders = Array.Empty<string>();

            profileWindowStartMs = long.MinValue / 2;
            lastPocComputeMs = long.MinValue / 2;
            pocPrice1 = 0;
            pocPrice2 = 0;
            pocHasValue1 = false;
            pocHasValue2 = false;
            profileVolumeByPrice.Clear();
            profileMaxVolume = 0;
            profileVolumeValid = false;

            lock (stateLock)
            {
                tapeBubbles.Clear();
                historicalBubbles.Clear();
                quotePoints.Clear();
                domColumns.Clear();
                currentBucketVolumes.Clear();
                profileTrades.Clear();
            }

            backfillAttempted = false;
            mtfInitAttempted = false;
            lastNewLastMs = 0;
            lastSubscribeMs = 0;
        }

        private void EnsureTapeTimer()
        {
            lock (timerLock)
            {
                if (tapeTimer != null)
                    return;
                tapeTimer = new Timer(OnTapeTick, null, 0, 33);
            }
        }

        private void StopTapeTimer()
        {
            Timer t;
            lock (timerLock)
            {
                t = tapeTimer;
                tapeTimer = null;
            }
            try { t?.Dispose(); } catch { }
        }

        /// <summary>
        /// QT restart / workspace restore esetén OnInit sokszor Symbol nélkül fut.
        /// OnUpdate / timer / paint hívásakor újra-attacholjuk a runtime függőségeket.
        /// </summary>
        private void EnsureRuntimeReady()
        {
            if (!clock.IsRunning)
                clock.Start();

            RecoverChartBindings();
            RebindIfHistoryOrSymbolChanged();
            EnsureHistoryHooks();
            EnsureTapeTimer();
            EnsureSymbolSubscriptions();
            EnsureNewLastAlive();
            EnsureMtfInitialized();
            EnsureBackfillStarted();
        }

        /// <summary>
        /// Chart megnyitás / instrumentum / timeframe váltáskor a HistoricalData példány cserélődik.
        /// Ha ez OnInit nélkül történik, a régi feliratkozás és a leállított timer miatt a tape meghal.
        /// </summary>
        private void RebindIfHistoryOrSymbolChanged()
        {
            var history = ResolveActiveHistory();
            var symbol = ResolveActiveSymbol();

            bool historyChanged = !ReferenceEquals(boundHistory, history);
            bool symbolChanged = subscribedSymbol != null && !IsSameSymbol(subscribedSymbol, symbol);

            if (!historyChanged && !symbolChanged)
                return;

            // Első kötés OnInit után: csak jegyezzük, ne reseteljünk újra.
            if (boundHistory == null && subscribedSymbol == null && historyChanged && symbol == null && history == null)
                return;

            if (boundHistory != null || subscribedSymbol != null)
            {
                ResetTapeRuntime(restartClock: true);
                UnsubscribeSymbolEvents();
            }

            boundHistory = history;
        }

        private HistoricalData ResolveActiveHistory()
        {
            try
            {
                if (this.HistoricalData != null)
                    return this.HistoricalData;
            }
            catch { }

            return recoveredHistory;
        }

        private Symbol ResolveActiveSymbol()
        {
            try
            {
                if (this.Symbol != null)
                    return this.Symbol;
            }
            catch { }

            try
            {
                var historySymbol = ResolveActiveHistory()?.Symbol;
                if (historySymbol != null)
                    return historySymbol;
            }
            catch { }

            return recoveredSymbol;
        }

        /// <summary>
        /// Váltáskor a Quantower OnClear-t hív, OnInit-et nem. Ilyenkor this.Symbol
        /// és this.HistoricalData null marad, miközben a chart tovább él.
        /// A chart objektumról visszafejtjük a Symbol/History kötést.
        /// </summary>
        private void RecoverChartBindings()
        {
            try
            {
                if (this.Symbol != null)
                    recoveredSymbol = this.Symbol;
            }
            catch { }

            try
            {
                if (this.HistoricalData != null)
                    recoveredHistory = this.HistoricalData;
            }
            catch { }

            if (this.Symbol != null && this.HistoricalData != null)
            {
                debugRecoverInfo = "native";
                return;
            }

            if (this.Symbol == null && recoveredSymbol != null && recoveredHistory != null)
            {
                debugRecoverInfo = (recoveredSymbol.Name ?? "?") + "/hd:" + SafeHistoryCountOf(recoveredHistory);
                return;
            }

            var chart = this.CurrentChart;
            if (chart == null)
            {
                debugRecoverInfo = "no-chart";
                return;
            }

            if (recoveredSymbol == null)
                recoveredSymbol = FindTypedMember<Symbol>(chart, "Symbol")
                    ?? FindTypedMember<Symbol>(chart.MainWindow, "Symbol")
                    ?? FindTypedMemberDeep<Symbol>(chart, 0);

            if (recoveredHistory == null)
                recoveredHistory = FindTypedMember<HistoricalData>(chart, "HistoricalData")
                    ?? FindTypedMember<HistoricalData>(chart, "History")
                    ?? FindTypedMember<HistoricalData>(chart.MainWindow, "HistoricalData")
                    ?? FindTypedMemberDeep<HistoricalData>(chart, 0);

            if (recoveredSymbol == null && recoveredHistory?.Symbol != null)
                recoveredSymbol = recoveredHistory.Symbol;

            debugRecoverInfo = (recoveredSymbol?.Name ?? "null") + "/hd:" + SafeHistoryCountOf(recoveredHistory);
        }

        private static string SafeHistoryCountOf(HistoricalData hd)
        {
            try { return hd == null ? "-" : hd.Count.ToString(); }
            catch { return "?"; }
        }

        private static T FindTypedMember<T>(object obj, string name) where T : class
        {
            if (obj == null || string.IsNullOrEmpty(name))
                return null;

            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            try
            {
                var prop = obj.GetType().GetProperty(name, flags);
                if (prop != null && typeof(T).IsAssignableFrom(prop.PropertyType))
                    return prop.GetValue(obj) as T;
            }
            catch { }

            try
            {
                var field = obj.GetType().GetField(name, flags);
                if (field != null && typeof(T).IsAssignableFrom(field.FieldType))
                    return field.GetValue(obj) as T;
            }
            catch { }

            return null;
        }

        private static T FindTypedMemberDeep<T>(object obj, int depth) where T : class
        {
            if (obj == null || depth > 2)
                return null;

            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            Type type;
            try { type = obj.GetType(); }
            catch { return null; }

            try
            {
                foreach (var prop in type.GetProperties(flags))
                {
                    if (prop.GetIndexParameters().Length > 0) continue;
                    if (!typeof(T).IsAssignableFrom(prop.PropertyType)) continue;
                    try
                    {
                        if (prop.GetValue(obj) is T match)
                            return match;
                    }
                    catch { }
                }
            }
            catch { }

            if (depth >= 2)
                return null;

            try
            {
                foreach (var prop in type.GetProperties(flags))
                {
                    if (prop.GetIndexParameters().Length > 0) continue;
                    if (prop.PropertyType.IsPrimitive || prop.PropertyType == typeof(string)) continue;
                    if (typeof(Delegate).IsAssignableFrom(prop.PropertyType)) continue;
                    object child;
                    try { child = prop.GetValue(obj); }
                    catch { continue; }
                    if (child == null || ReferenceEquals(child, obj)) continue;
                    var nested = FindTypedMemberDeep<T>(child, depth + 1);
                    if (nested != null) return nested;
                }
            }
            catch { }

            return null;
        }

        private static bool IsSameSymbol(Symbol a, Symbol b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null) return false;
            try
            {
                if (!string.IsNullOrEmpty(a.UniqueId) && a.UniqueId == b.UniqueId)
                    return true;
            }
            catch { }
            return false;
        }

        private void EnsureSymbolSubscriptions()
        {
            var symbol = ResolveActiveSymbol();
            if (subscribedSymbol != null && IsSameSymbol(subscribedSymbol, symbol) && ReferenceEquals(subscribedSymbol, symbol))
                return;

            UnsubscribeSymbolEvents();

            if (symbol == null)
                return;

            try
            {
                // Defensive: leiratkozás előbb, hogy ne duplázódjon a handler.
                symbol.NewLast -= Symbol_NewLast;
                symbol.NewLevel2 -= Symbol_NewLevel2;
                symbol.NewLast += Symbol_NewLast;
                // L2: a feliratkozás kéri a vendor order book streamjét (heatmap-hez szükséges).
                symbol.NewLevel2 += Symbol_NewLevel2;
                subscribedSymbol = symbol;
                lastSubscribeMs = clock.IsRunning ? clock.ElapsedMilliseconds : 0;
            }
            catch
            {
                subscribedSymbol = null;
            }
        }

        /// <summary>
        /// Instrumentumváltás után a NewLast feliratkozás néha "élőnek" tűnik, de nem jön tick.
        /// Ha a timer fut és régóta nincs trade, újrafeliratkozunk.
        /// </summary>
        private void EnsureNewLastAlive()
        {
            if (subscribedSymbol == null)
                return;

            long now = clock.IsRunning ? clock.ElapsedMilliseconds : 0;
            long lastAliveMs = lastNewLastMs > 0 ? lastNewLastMs : lastSubscribeMs;
            if (lastAliveMs > 0 && now - lastAliveMs < 8000)
                return;
            if (lastAliveMs <= 0 && now < 8000)
                return;

            var symbol = subscribedSymbol;
            subscribedSymbol = null;
            try
            {
                symbol.NewLast -= Symbol_NewLast;
                symbol.NewLevel2 -= Symbol_NewLevel2;
            }
            catch { }

            EnsureSymbolSubscriptions();
            lastNewLastMs = now; // ne pörögjön újra 8 mp-ig
        }

        private void EnsureHistoryHooks()
        {
            var history = ResolveActiveHistory();
            if (ReferenceEquals(hookedHistory, history))
                return;

            UnhookHistoryEvents();
            if (history == null)
                return;

            try
            {
                history.NewHistoryItem += History_NewHistoryItem;
                history.HistoryItemUpdated += History_HistoryItemUpdated;
                hookedHistory = history;
            }
            catch
            {
                hookedHistory = null;
            }
        }

        private void UnhookHistoryEvents()
        {
            if (hookedHistory == null)
                return;

            try
            {
                hookedHistory.NewHistoryItem -= History_NewHistoryItem;
                hookedHistory.HistoryItemUpdated -= History_HistoryItemUpdated;
            }
            catch { }

            hookedHistory = null;
        }

        private void History_NewHistoryItem(object sender, HistoryEventArgs e)
        {
            try { EnsureRuntimeReady(); } catch { }
        }

        private void History_HistoryItemUpdated(object sender, HistoryEventArgs e)
        {
            try { EnsureRuntimeReady(); } catch { }
        }

        private void UnsubscribeSymbolEvents()
        {
            if (subscribedSymbol == null)
                return;

            try
            {
                subscribedSymbol.NewLast -= Symbol_NewLast;
                subscribedSymbol.NewLevel2 -= Symbol_NewLevel2;
            }
            catch { }

            subscribedSymbol = null;
        }

        private void EnsureMtfInitialized()
        {
            if (!ShowMtf3Ma)
                return;
            if (ma1 != null)
                return;
            if (this.Symbol == null || this.HistoricalData == null || this.HistoricalData.Count == 0)
                return;
            if (mtfInitAttempted)
                return;

            mtfInitAttempted = true;
            try { InitMtf3Ma(); }
            catch
            {
                // Átmeneti QT init hiba: engedjük újrapróbálni, amint lesz Symbol/history.
                mtfInitAttempted = false;
            }
        }

        private void EnsureBackfillStarted()
        {
            if (backfillAttempted)
                return;
            if (ResolveActiveSymbol() == null)
                return;

            bool vp = IsVolumeProfileActive && VolumeProfileBackfill;
            bool hist = ShowHistoricalBubbles && HistoricalBubbleBackfill;
            if (!vp && !hist)
            {
                backfillAttempted = true;
                return;
            }

            backfillAttempted = true;
            StartBackgroundBackfill();
        }

        private void UpdateShortName()
        {
            string heatmap = ShowHeatmap ? "on" : "off";
            string openOrder = ShowOpenOrderIndicator ? "on" : "off";
            string hist = ShowHistoricalBubbles ? $"on/{MaxHistoricalBubbles}" : "off";
            string vp = IsVolumeProfileActive
                ? $"on/{VolumeProfileWindowMin}min/{(VolumeProfileRolling ? "roll" : "fix")}{(VolumeProfileBackfill ? "/bf" : "")}{(ShowMarketProfile ? "/mp" : "")}{(ShowVolumeProfilePoc ? "/poc" : "")}"
                : "off";
            this.ShortName = $"VolaBubbles Tape (Speed: {TapeSpeedPxPerSec}px/s, Width: {TapeWidthBars} bars, Bucket: {BucketMs}ms, Heatmap: {heatmap}, Hist: {hist}, OpenOrder: {openOrder}, VP: {vp})";
        }

        private double GetRoundedPrice(double price)
        {
            double step = GetActualStep();
            return Math.Round(price / step) * step;
        }

        private double GetActualStep()
        {
            var symbol = ResolveActiveSymbol();
            if (symbol == null) return PriceStep > 0 ? PriceStep : 0.25;
            if (PriceStep <= 0 || PriceStep < symbol.TickSize)
                return symbol.TickSize;
            return PriceStep;
        }

        private void Symbol_NewLevel2(Symbol symbol, Level2Quote level2, DOMQuote dom)
        {
            // A feliratkozás kéri az L2 streamet; friss DOM esetén azonnal mintavétel (throttle SampleDom-ban).
            if (!ShowHeatmap) return;

            long now = clock.ElapsedMilliseconds;
            lock (stateLock)
                SampleDom(now);
        }

        private void Symbol_NewLast(Symbol symbol, Last last)
        {
            try
            {
                if (last == null || last.Size <= 0) return;

                debugNewLastCount++;
                lastNewLastMs = clock.IsRunning ? clock.ElapsedMilliseconds : lastNewLastMs;

                double roundedPrice = GetRoundedPrice(last.Price);
                long now = clock.ElapsedMilliseconds;
                var aggressor = ResolveAggressor(last);

                lock (stateLock)
                {
                    // A volume profile minden trade-et regisztrál, aggressor flag-től függetlenül.
                    if (IsVolumeProfileActive)
                    {
                        profileTrades.Add(new ProfileTrade
                        {
                            TimeMs = now,
                            Price = roundedPrice,
                            Size = last.Size
                        });
                    }

                    if (aggressor == AggressorFlag.NotSet)
                    {
                        debugNewLastRejectedCount++;
                        return;
                    }

                    debugNewLastAcceptedCount++;

                    if (!currentBucketVolumes.TryGetValue(roundedPrice, out var pld))
                    {
                        pld = new PriceLevelData();
                        currentBucketVolumes[roundedPrice] = pld;
                    }

                    if (aggressor == AggressorFlag.Buy)
                        pld.BuyVolume += last.Size;
                    else
                        pld.SellVolume += last.Size;
                }
            }
            catch { /* instrumentumváltás közbeni tick ne ölje meg a feliratkozást */ }
        }

        private AggressorFlag ResolveAggressor(Last last)
        {
            if (last.AggressorFlag == AggressorFlag.Buy || last.AggressorFlag == AggressorFlag.Sell)
                return last.AggressorFlag;

            try
            {
                if (last.TickDirection == TickDirection.Up)
                    return AggressorFlag.Buy;
                if (last.TickDirection == TickDirection.Down)
                    return AggressorFlag.Sell;
            }
            catch { }

            try
            {
                var symbol = ResolveActiveSymbol();
                if (symbol != null)
                {
                    if (symbol.Ask > 0 && last.Price >= symbol.Ask)
                        return AggressorFlag.Buy;
                    if (symbol.Bid > 0 && last.Price <= symbol.Bid)
                        return AggressorFlag.Sell;
                }
            }
            catch { }

            return AggressorFlag.NotSet;
        }

        private void OnTapeTick(object state)
        {
            try
            {
                debugTimerCount++;
                EnsureRuntimeReady();
                long now = clock.ElapsedMilliseconds;

                lock (stateLock)
                {
                    if (now - currentBucketStartMs >= BucketMs)
                        FlushBucket(now);

                    AddQuotePoint(now);
                    SampleDom(now);

                    // Idő-alapú lejárat: az elemek addig élnek, amíg jobbra ki nem futnak a tape sávból.
                    var chart = this.CurrentChart;
                    double barsWidth = chart?.BarsWidth ?? 0.0;
                    if (barsWidth > 0 && TapeSpeedPxPerSec > 0 && TapeWidthBars > 0)
                    {
                        double tapeDurationMs = (TapeWidthBars * barsWidth / TapeSpeedPxPerSec) * 1000.0;
                        tapeBubbles.RemoveAll(b => (now - b.SpawnMs) > tapeDurationMs);
                        quotePoints.RemoveAll(q => (now - q.SpawnMs) > tapeDurationMs);

                        // A heatmap oszlopokat addig tartjuk, ameddig vagy a tape sávban
                        // látszanak, vagy a futó max decay ablakon belül vannak.
                        double heatmapRetentionMs = Math.Max(tapeDurationMs, HeatmapDecaySec * 1000.0);
                        domColumns.RemoveAll(c => (now - c.SpawnMs) > heatmapRetentionMs);
                    }

                    if (tapeBubbles.Count > MaxBubblesOnTape)
                    {
                        int removeCount = tapeBubbles.Count - MaxBubblesOnTape;
                        tapeBubbles.RemoveRange(0, removeCount);
                    }

                    MaintainVolumeProfile(now);
                }

                UpdateOpenOrderState(now);

                try { this.CurrentChart?.RedrawBuffer(); }
                catch { /* chart not ready */ }

                MaybeWriteDebugHeartbeat();
            }
            catch (Exception ex)
            {
                debugLastError = "Timer: " + ex.Message;
            }
        }

        private void FlushBucket(long now)
        {
            if (currentBucketVolumes.Count == 0)
            {
                currentBucketStartMs = now;
                return;
            }

            // GetChartX a chart bar TimeLeft időzónájával dolgozik — ne UTC now-t használjunk,
            // különben a bubik a chart periódusától függően elcsúsznak / eltűnnek.
            DateTime chartTime = GetHistoricalBubbleChartTime();
            foreach (var kvp in currentBucketVolumes)
            {
                double delta = kvp.Value.BuyVolume - kvp.Value.SellVolume;
                double volume = kvp.Value.BuyVolume + kvp.Value.SellVolume;
                if (Math.Abs(delta) >= DeltaThreshold)
                {
                    tapeBubbles.Add(new TapeBubble
                    {
                        SpawnMs = now,
                        Price = kvp.Key,
                        Delta = delta,
                        Volume = volume
                    });
                    debugSpawnedTapeBubbles++;
                }

                if (ShowHistoricalBubbles)
                    AddHistoricalBubbleFromBucket(chartTime, kvp.Key, delta, volume);
            }

            if (ShowHistoricalBubbles)
                TrimHistoricalBubbles();

            currentBucketVolumes.Clear();
            currentBucketStartMs = now;
            debugFlushCount++;
        }

        private static DateTime GetCurrentChartTime()
        {
            try { return Core.Instance?.TimeUtils?.DateTimeUtcNow ?? DateTime.UtcNow; }
            catch { return DateTime.UtcNow; }
        }

        /// <summary>
        /// Chart-koordinátákhoz igazított idő: a legfrissebb bar TimeLeft-je,
        /// hogy a hisztorikus bubik a gyertyákkal egy vonalban rajzolódjanak.
        /// </summary>
        private DateTime GetHistoricalBubbleChartTime()
        {
            try
            {
                var hd = ResolveActiveHistory();
                if (hd != null && hd.Count > 0 && hd[0] != null)
                    return hd[0].TimeLeft;
            }
            catch { /* chart history not ready */ }

            return GetCurrentChartTime();
        }

        private void TrimHistoricalBubbles()
        {
            int max = MaxHistoricalBubbles > 0 ? MaxHistoricalBubbles : 300;
            if (historicalBubbles.Count <= max) return;
            historicalBubbles.RemoveRange(0, historicalBubbles.Count - max);
        }

        private int GetHistoricalDeltaThreshold()
        {
            return HistoricalDeltaThreshold > 0 ? HistoricalDeltaThreshold : 1;
        }

        private void AddHistoricalBubbleFromBucket(DateTime chartTime, double price, double delta, double volume)
        {
            if (!ShowHistoricalBubbles) return;
            if (Math.Abs(delta) < GetHistoricalDeltaThreshold()) return;

            historicalBubbles.Add(new HistoricalBubble
            {
                TimeLeft = chartTime,
                Price = price,
                Delta = delta,
                Volume = volume
            });
        }

        private void AddQuotePoint(long now)
        {
            var quoteSymbol = ResolveActiveSymbol();
            if (!ShowBidAskLines || quoteSymbol == null) return;
            if (now - lastQuoteSampleMs < QuoteSampleIntervalMs) return;

            double bid = quoteSymbol.Bid;
            double ask = quoteSymbol.Ask;
            if (bid <= 0 && ask <= 0) return;

            quotePoints.Add(new QuotePoint
            {
                SpawnMs = now,
                Bid = bid,
                Ask = ask
            });

            lastQuoteSampleMs = now;
        }

        private void SampleDom(long now)
        {
            var domSymbol = ResolveActiveSymbol();
            if (!ShowHeatmap || domSymbol == null) return;
            if (HeatmapSampleMs > 0 && now - lastHeatmapSampleMs < HeatmapSampleMs) return;

            var dom = domSymbol.DepthOfMarket;
            if (dom == null) return;

            try
            {
                double step = GetActualStep();
                int levelsCount = HeatmapDepthLevels;
                if (step > 0 && HeatmapPriceRange > 0)
                {
                    int needed = (int)Math.Ceiling(HeatmapPriceRange / step) + 2;
                    if (needed > levelsCount) levelsCount = needed;
                }
                if (levelsCount < 1) levelsCount = 1;
                if (levelsCount > 1000) levelsCount = 1000;

                var pars = new GetLevel2ItemsParameters
                {
                    AggregateMethod = AggregateMethod.ByPriceLVL,
                    LevelsCount = levelsCount,
                    CustomTickSize = step,
                    CalculateCumulative = false
                };

                var snapshot = dom.GetDepthOfMarketAggregatedCollections(pars);
                if (snapshot == null) return;

                var bids = ToDomLevels(snapshot.Bids);
                var asks = ToDomLevels(snapshot.Asks);

                if (bids.Length == 0 && asks.Length == 0) return;

                double maxSize = 0;
                for (int i = 0; i < bids.Length; i++)
                    if (bids[i].Size > maxSize) maxSize = bids[i].Size;
                for (int i = 0; i < asks.Length; i++)
                    if (asks[i].Size > maxSize) maxSize = asks[i].Size;

                domColumns.Add(new DomColumn
                {
                    SpawnMs = now,
                    Bids = bids,
                    Asks = asks,
                    MaxSize = maxSize
                });

                lastHeatmapSampleMs = now;
            }
            catch { /* vendor nem ad L2-t / pillanatnyi hiba */ }
        }

        private static DomLevel[] ToDomLevels(IEnumerable<Level2Item> src)
        {
            if (src == null) return Array.Empty<DomLevel>();
            var list = new List<DomLevel>();
            foreach (var item in src)
            {
                if (item == null) continue;
                if (item.Size <= 0) continue;
                list.Add(new DomLevel { Price = item.Price, Size = item.Size });
            }
            return list.ToArray();
        }

        public override void OnPaintChart(PaintChartEventArgs args)
        {
            // QT restartkor a base line-series paint elszállhat (MTF még nincs kész) —
            // ne blokkolja a tape rajzolást.
            try { base.OnPaintChart(args); } catch { }

            debugPaintCount++;
            float debugTapeLeft = 0, debugTapeRight = 0;
            int debugTapeBubbles = 0, debugQuotes = 0, debugBuckets = 0;

            try
            {
                EnsureRuntimeReady();

                var chart = this.CurrentChart;
                if (chart == null)
                {
                    MarkPaintSkip("chart=null");
                    try { DrawDebugOverlay(args, debugTapeLeft, debugTapeRight, debugTapeBubbles, debugQuotes, debugBuckets); } catch { }
                    return;
                }

                // Chart overlay-k — history/tape nélkül is rajzolódnak.
                try { DrawOpenOrderIndicator(args); } catch { }
                if (PriceTargetsFeatureEnabled)
                {
                    try { DrawPriceTargetsTickLabel(args); } catch { }
                }
                UpdateShortName();

                var mainWindow = chart.MainWindow;
                if (mainWindow == null)
                {
                    MarkPaintSkip("MainWindow=null");
                    try { DrawDebugOverlay(args, debugTapeLeft, debugTapeRight, debugTapeBubbles, debugQuotes, debugBuckets); } catch { }
                    return;
                }

                var converter = mainWindow.CoordinatesConverter;
                if (converter == null)
                {
                    MarkPaintSkip("converter=null");
                    try { DrawDebugOverlay(args, debugTapeLeft, debugTapeRight, debugTapeBubbles, debugQuotes, debugBuckets); } catch { }
                    return;
                }

                // Instrumentumváltás után a HistoricalData átmenetileg üres lehet,
                // miközben a chart már mutat gyertyákat — a tape-et ilyenkor is rajzoljuk.
                bool layoutOk = TryGetTapeLayout(chart, mainWindow, converter, out float tapeLeftX, out float tapeRightX, out float top, out float height);
                debugTapeLeft = tapeLeftX;
                debugTapeRight = tapeRightX;

                lock (stateLock)
                {
                    debugTapeBubbles = tapeBubbles.Count;
                    debugQuotes = quotePoints.Count;
                    debugBuckets = currentBucketVolumes.Count;
                }

                if (!layoutOk || args.Graphics == null)
                {
                    MarkPaintSkip(!layoutOk ? "tapeLayout=fail barsW=" + chart.BarsWidth.ToString("0.##") : "Graphics=null");
                }
                else
                {
                    debugLastPaintSkip = "ok";
                    Graphics gr = args.Graphics;
                    var state = gr.Save();
                    try
                    {
                        gr.SmoothingMode = SmoothingMode.AntiAlias;

                        try { DrawHistoricalBubbles(gr, converter, tapeLeftX, top, height); } catch { }

                        gr.SetClip(new RectangleF(tapeLeftX, top, tapeRightX - tapeLeftX, height));

                        if (ShowHeatmap)
                        {
                            try
                            {
                                long now = clock.ElapsedMilliseconds;
                                lock (stateLock)
                                    SampleDom(now);
                                DrawHeatmap(gr, converter, tapeLeftX, tapeRightX);
                            }
                            catch { }
                        }

                        try { DrawMarketProfile(gr, converter, tapeLeftX, tapeRightX); } catch { }
                        try { DrawVolumeProfilePoc(gr, converter, tapeLeftX, tapeRightX); } catch { }
                        try { DrawBidAskLines(gr, converter, tapeLeftX, tapeRightX); } catch { }
                        try { DrawBubbles(gr, converter, tapeLeftX, tapeRightX); } catch { }
                    }
                    finally
                    {
                        gr.Restore(state);
                    }
                }

                try { PaintMtfRoundLevels(args); } catch { }
                try { PaintMtfBiasTape(args); } catch { }
                try { DrawDebugOverlay(args, debugTapeLeft, debugTapeRight, debugTapeBubbles, debugQuotes, debugBuckets); } catch { }
            }
            catch (Exception ex)
            {
                debugLastError = "Paint: " + ex.Message;
                MarkPaintSkip("paint-ex");
                try { DrawDebugOverlay(args, debugTapeLeft, debugTapeRight, debugTapeBubbles, debugQuotes, debugBuckets); } catch { }
            }
        }

        private void MarkPaintSkip(string reason)
        {
            debugPaintSkipCount++;
            debugLastPaintSkip = reason ?? "";
        }

        private void DrawDebugOverlay(
            PaintChartEventArgs args,
            float tapeLeftX,
            float tapeRightX,
            int tapeBubbleCount,
            int quoteCount,
            int bucketCount)
        {
            if (!ShowDebugOverlay || args?.Graphics == null)
                return;

            long now = clock.IsRunning ? clock.ElapsedMilliseconds : 0;
            long lastAge = lastNewLastMs > 0 && now >= lastNewLastMs ? now - lastNewLastMs : -1;
            int histCount = 0;
            try { histCount = ResolveActiveHistory()?.Count ?? 0; } catch { }

            string[] lines =
            {
                "VB DEBUG  init=" + debugInitCount + " clear=" + debugClearCount + " last=" + debugLastLifecycle,
                "upd=" + debugUpdateCount + " paint=" + debugPaintCount + " timer=" + debugTimerCount + " clock=" + (clock.IsRunning ? "on" : "off") + " tmr=" + (tapeTimer != null ? "on" : "off"),
                "sym=" + SafeSymbolName() + " sub=" + SafeSubscribedName() + " hist=" + histCount + " count=" + SafeIndicatorCount() + " rec=" + debugRecoverInfo,
                "NewLast=" + debugNewLastCount + " ok=" + debugNewLastAcceptedCount + " skipAgg=" + debugNewLastRejectedCount + " ageMs=" + lastAge,
                "flush=" + debugFlushCount + " spawned=" + debugSpawnedTapeBubbles + " liveBub=" + tapeBubbleCount + " quotes=" + quoteCount + " bucketPx=" + bucketCount,
                "paintSkip=" + debugPaintSkipCount + " reason=" + debugLastPaintSkip + " tapeX=" + tapeLeftX.ToString("0") + ".." + tapeRightX.ToString("0"),
                "bid=" + SafeBidAsk() + " err=" + (string.IsNullOrEmpty(debugLastError) ? "-" : debugLastError)
            };

            var gr = args.Graphics;
            using (var font = new Font("Consolas", 8.5f, FontStyle.Bold))
            using (var bg = new SolidBrush(Color.FromArgb(190, 0, 0, 0)))
            using (var fg = new SolidBrush(Color.Yellow))
            {
                float x = args.Rectangle.Left + 8;
                float y = args.Rectangle.Top + 28;
                float maxW = 0;
                float lineH = font.GetHeight(gr) + 1;
                foreach (var line in lines)
                {
                    var sz = gr.MeasureString(line, font);
                    if (sz.Width > maxW) maxW = sz.Width;
                }
                gr.FillRectangle(bg, x - 4, y - 3, maxW + 10, lineH * lines.Length + 8);
                foreach (var line in lines)
                {
                    gr.DrawString(line, font, fg, x, y);
                    y += lineH;
                }
            }
        }

        private void MaybeWriteDebugHeartbeat()
        {
            if (!ShowDebugOverlay) return;
            long now = clock.IsRunning ? clock.ElapsedMilliseconds : 0;
            if (now - debugLastFileLogMs < 2000) return;
            debugLastFileLogMs = now;

            int liveBub = 0, quotes = 0, buckets = 0;
            lock (stateLock)
            {
                liveBub = tapeBubbles.Count;
                quotes = quotePoints.Count;
                buckets = currentBucketVolumes.Count;
            }

            DebugLog(
                "HB init=" + debugInitCount +
                " clear=" + debugClearCount +
                " life=" + debugLastLifecycle +
                " upd=" + debugUpdateCount +
                " paint=" + debugPaintCount +
                " timer=" + debugTimerCount +
                " tmr=" + (tapeTimer != null) +
                " sym=" + SafeSymbolName() +
                " sub=" + SafeSubscribedName() +
                " hist=" + SafeHistoryCount() +
                " rec=" + debugRecoverInfo +
                " lastN=" + debugNewLastCount +
                " lastOk=" + debugNewLastAcceptedCount +
                " lastSkip=" + debugNewLastRejectedCount +
                " flush=" + debugFlushCount +
                " spawned=" + debugSpawnedTapeBubbles +
                " liveBub=" + liveBub +
                " quotes=" + quotes +
                " buckets=" + buckets +
                " skip=" + debugLastPaintSkip +
                " err=" + debugLastError);
        }

        private void DebugLog(string message)
        {
            if (!ShowDebugOverlay) return;
            try
            {
                string line = DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + Environment.NewLine;
                lock (debugLogLock)
                {
                    var dir = Path.GetDirectoryName(DebugLogPath);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                        Directory.CreateDirectory(dir);
                    File.AppendAllText(DebugLogPath, line);
                }
            }
            catch { }

            try { Core.Instance?.Loggers?.Log(message, LoggingLevel.Trading); } catch { }
        }

        private string SafeSymbolName()
        {
            try { return ResolveActiveSymbol()?.Name ?? this.Symbol?.Name ?? "null"; }
            catch { return "?"; }
        }

        private string SafeSubscribedName()
        {
            try { return subscribedSymbol?.Name ?? "null"; }
            catch { return "?"; }
        }

        private string SafeHistoryCount()
        {
            try { return (ResolveActiveHistory()?.Count ?? -1).ToString(); }
            catch { return "?"; }
        }

        private string SafeIndicatorCount()
        {
            try { return this.Count.ToString(); }
            catch { return "?"; }
        }

        private string SafeBidAsk()
        {
            try
            {
                var s = ResolveActiveSymbol();
                if (s == null) return "null";
                return s.Bid.ToString("0.##") + "/" + s.Ask.ToString("0.##");
            }
            catch { return "?"; }
        }

        private bool TryGetTapeLayout(
            IChart chart,
            IChartWindow mainWindow,
            IChartWindowCoordinatesConverter converter,
            out float tapeLeftX,
            out float tapeRightX,
            out float top,
            out float height)
        {
            tapeLeftX = 0;
            tapeRightX = 0;
            top = 0;
            height = 0;

            if (chart == null || mainWindow == null || converter == null)
                return false;

            double barsWidth = chart.BarsWidth;
            if (barsWidth <= 0)
                barsWidth = 8;

            var clientRect = mainWindow.ClientRectangle;
            top = clientRect.Top;
            height = clientRect.Bottom - clientRect.Top;
            if (height <= 0)
                return false;

            if (!TryGetLastBarLeftX(converter, out float lastBarLeftX))
            {
                int rightOffset = 0;
                try { rightOffset = Math.Max(0, chart.RightOffset); } catch { }
                lastBarLeftX = clientRect.Right - (rightOffset + 1) * (float)barsWidth;
            }

            tapeLeftX = lastBarLeftX + (float)barsWidth;
            int widthBars = TapeWidthBars > 0 ? TapeWidthBars : 20;
            tapeRightX = tapeLeftX + widthBars * (float)barsWidth;

            // Ha a számolt tape teljesen kicsúszik a látható ablakból, a chart jobb szélére dokkoljuk.
            if (tapeRightX < clientRect.Left + 2 || tapeLeftX > clientRect.Right - 2)
            {
                float width = Math.Max(40f, widthBars * (float)barsWidth);
                tapeRightX = clientRect.Right;
                tapeLeftX = Math.Max(clientRect.Left, tapeRightX - width);
            }

            return tapeRightX > tapeLeftX + 1;
        }

        private bool TryGetLastBarLeftX(IChartWindowCoordinatesConverter converter, out float lastBarLeftX)
        {
            lastBarLeftX = 0;
            try
            {
                var hd = ResolveActiveHistory();
                if (hd != null && hd.Count > 0 && hd[0] != null)
                {
                    lastBarLeftX = (float)converter.GetChartX(hd[0].TimeLeft);
                    if (IsFinite(lastBarLeftX))
                        return true;
                }
            }
            catch { }

            try
            {
                if (this.Count > 0)
                {
                    lastBarLeftX = (float)converter.GetChartX(Time(0));
                    if (IsFinite(lastBarLeftX))
                        return true;
                }
            }
            catch { }

            return false;
        }

        private void DrawBidAskLines(Graphics gr, IChartWindowCoordinatesConverter converter, float tapeLeftX, float tapeRightX)
        {
            if (!ShowBidAskLines) return;

            long now = clock.ElapsedMilliseconds;

            QuotePoint[] snapshot;
            lock (stateLock)
            {
                AddQuotePoint(now);
                snapshot = quotePoints.ToArray();
            }

            using (var bidPen = new Pen(BidLineColor, 2.5f))
            using (var askPen = new Pen(AskLineColor, 2.5f))
            {
                PointF? previousBid = null;
                PointF? previousAsk = null;
                PointF? lastBid = null;
                PointF? lastAsk = null;

                foreach (var quote in snapshot)
                {
                    double elapsedSec = (now - quote.SpawnMs) / 1000.0;
                    float x = tapeLeftX + (float)(elapsedSec * TapeSpeedPxPerSec);
                    if (x < tapeLeftX || x > tapeRightX) continue;

                    if (quote.Bid > 0)
                    {
                        var point = new PointF(x, (float)converter.GetChartY(quote.Bid));
                        if (previousBid.HasValue)
                            gr.DrawLine(bidPen, previousBid.Value, point);
                        previousBid = point;
                        lastBid = point;
                    }

                    if (quote.Ask > 0)
                    {
                        var point = new PointF(x, (float)converter.GetChartY(quote.Ask));
                        if (previousAsk.HasValue)
                            gr.DrawLine(askPen, previousAsk.Value, point);
                        previousAsk = point;
                        lastAsk = point;
                    }
                }

                DrawLiveQuoteFallback(gr, converter, tapeLeftX, tapeRightX, lastBid, lastAsk);
            }
        }

        private void DrawLiveQuoteFallback(
            Graphics gr,
            IChartWindowCoordinatesConverter converter,
            float tapeLeftX,
            float tapeRightX,
            PointF? lastBid,
            PointF? lastAsk)
        {
            var liveSymbol = ResolveActiveSymbol();
            if (liveSymbol == null) return;

            double bid = liveSymbol.Bid;
            double ask = liveSymbol.Ask;

            // A "farkat" halványan és vékonyabban húzzuk ki, hogy ne tűnjön ugyanolyan tömörnek,
            // mint a buborékokkal mozgó történeti trail.
            using (var bidFadedPen = new Pen(Fade(BidLineColor, 0.35f), 1f))
            using (var askFadedPen = new Pen(Fade(AskLineColor, 0.35f), 1f))
            {
                if (bid > 0)
                {
                    float y = (float)converter.GetChartY(bid);
                    float startX = lastBid?.X ?? tapeLeftX;
                    if (startX < tapeRightX)
                        gr.DrawLine(bidFadedPen, startX, y, tapeRightX, y);
                }

                if (ask > 0)
                {
                    float y = (float)converter.GetChartY(ask);
                    float startX = lastAsk?.X ?? tapeLeftX;
                    if (startX < tapeRightX)
                        gr.DrawLine(askFadedPen, startX, y, tapeRightX, y);
                }
            }
        }

        private static Color Fade(Color color, float factor)
        {
            int alpha = (int)Math.Round(color.A * factor);
            if (alpha < 0) alpha = 0;
            if (alpha > 255) alpha = 255;
            return Color.FromArgb(alpha, color.R, color.G, color.B);
        }

        // --- Heatmap segédek (hot paletta + futó max + rajzolás) ---

        private static readonly (double Stop, Color Color)[] HeatStops =
        {
            (0.00, Color.FromArgb(0, 0, 0, 0)),
            (0.10, Color.FromArgb(120, 20, 30, 120)),
            (0.45, Color.FromArgb(180, 110, 30, 150)),
            (0.75, Color.FromArgb(220, 220, 50, 30)),
            (1.00, Color.FromArgb(255, 255, 230, 60)),
        };

        private static Color LerpStops((double Stop, Color Color)[] stops, double t)
        {
            if (t <= stops[0].Stop) return stops[0].Color;
            if (t >= stops[stops.Length - 1].Stop) return stops[stops.Length - 1].Color;

            for (int i = 1; i < stops.Length; i++)
            {
                if (t <= stops[i].Stop)
                {
                    double range = stops[i].Stop - stops[i - 1].Stop;
                    double local = range > 0 ? (t - stops[i - 1].Stop) / range : 0;
                    return LerpColor(stops[i - 1].Color, stops[i].Color, local);
                }
            }
            return stops[stops.Length - 1].Color;
        }

        private static Color LerpColor(Color a, Color b, double t)
        {
            if (t < 0) t = 0;
            if (t > 1) t = 1;
            int A = (int)Math.Round(a.A + (b.A - a.A) * t);
            int R = (int)Math.Round(a.R + (b.R - a.R) * t);
            int G = (int)Math.Round(a.G + (b.G - a.G) * t);
            int B = (int)Math.Round(a.B + (b.B - a.B) * t);
            return Color.FromArgb(A, R, G, B);
        }

        private Color HeatColor(double size, double runningMax)
        {
            if (size <= 0 || runningMax <= 0) return Color.Transparent;

            double t = size / runningMax;
            if (t < 0) t = 0;
            if (t > 1) t = 1;

            double gamma = HeatmapGamma;
            if (gamma <= 0) gamma = 1;
            t = Math.Pow(t, gamma);

            double minT = HeatmapMinAlphaPercent / 100.0;
            if (minT > 0 && t < minT) return Color.Transparent;

            Color color = LerpStops(HeatStops, t);

            double opacity = HeatmapOpacity;
            if (opacity < 0) opacity = 0;
            if (opacity > 1) opacity = 1;
            if (opacity < 1.0)
            {
                int scaledAlpha = (int)Math.Round(color.A * opacity);
                if (scaledAlpha < 0) scaledAlpha = 0;
                if (scaledAlpha > 255) scaledAlpha = 255;
                color = Color.FromArgb(scaledAlpha, color.R, color.G, color.B);
            }

            return color;
        }

        private double ComputeRunningMaxSize(long now)
        {
            double max = 0;
            long windowMs = (long)HeatmapDecaySec * 1000L;
            if (windowMs <= 0) windowMs = 1000;

            for (int i = 0; i < domColumns.Count; i++)
            {
                var col = domColumns[i];
                if ((now - col.SpawnMs) > windowMs) continue;
                if (col.MaxSize > max) max = col.MaxSize;
            }

            return max > 0 ? max : 1.0;
        }

        private void DrawHeatmap(Graphics gr, IChartWindowCoordinatesConverter converter, float tapeLeftX, float tapeRightX)
        {
            long now = clock.ElapsedMilliseconds;

            DomColumn[] snapshot;
            double runningMax;
            lock (stateLock)
            {
                snapshot = domColumns.ToArray();
                runningMax = ComputeRunningMaxSize(now);
            }

            if (snapshot.Length == 0) return;

            double midPrice = GetCurrentMidPrice();
            if (midPrice <= 0) return;

            double step = GetActualStep();
            if (step <= 0) step = 0.25;

            double rangeAbsolute = HeatmapPriceRange > 0 ? HeatmapPriceRange : double.PositiveInfinity;

            // Az oszlopok aktuális X koordinátái előre, hogy a téglalap szélessége
            // a szomszédjához igazodhasson (hézagmentes folytonosság).
            // snapshot[i] indexelése: 0 = legrégebbi spawn (nagy X, jobb oldal),
            //                         N-1 = legújabb spawn (kicsi X, bal oldal).
            var xs = new float[snapshot.Length];
            for (int i = 0; i < snapshot.Length; i++)
            {
                double elapsedSec = (now - snapshot[i].SpawnMs) / 1000.0;
                xs[i] = tapeLeftX + (float)(elapsedSec * TapeSpeedPxPerSec);
            }

            float defaultWidth = (float)Math.Max(1.0, TapeSpeedPxPerSec * HeatmapSampleMs / 1000.0);
            float halfDefault = defaultWidth / 2f;

            var prevSmoothing = gr.SmoothingMode;
            gr.SmoothingMode = SmoothingMode.None;

            try
            {
                for (int i = 0; i < snapshot.Length; i++)
                {
                    float x = xs[i];
                    // jobb él: félúton a régebbi szomszéd felé (i-1, nagyobb X);
                    // ha nincs régebbi szomszéd, a default szélesség felét adjuk hozzá.
                    float xRight = (i > 0) ? (x + xs[i - 1]) / 2f : x + halfDefault;
                    // bal él: félúton a frissebb szomszéd felé (i+1, kisebb X);
                    // ha nincs frissebb szomszéd, a default szélesség felét vonjuk le.
                    float xLeft = (i < snapshot.Length - 1) ? (xs[i + 1] + x) / 2f : x - halfDefault;

                    if (xRight < tapeLeftX || xLeft > tapeRightX) continue;

                    float colW = xRight - xLeft;
                    if (colW < 1f) colW = 1f;

                    DrawHeatmapColumn(gr, converter, xLeft, colW, step, runningMax, midPrice, rangeAbsolute, snapshot[i].Bids);
                    DrawHeatmapColumn(gr, converter, xLeft, colW, step, runningMax, midPrice, rangeAbsolute, snapshot[i].Asks);
                }
            }
            finally
            {
                gr.SmoothingMode = prevSmoothing;
            }
        }

        private double GetCurrentMidPrice()
        {
            if (this.Symbol == null) return 0;

            double bid = this.Symbol.Bid;
            double ask = this.Symbol.Ask;

            if (bid > 0 && ask > 0) return (bid + ask) / 2.0;
            if (bid > 0) return bid;
            if (ask > 0) return ask;

            double last = this.Symbol.Last;
            return last > 0 ? last : 0;
        }

        private void DrawHeatmapColumn(
            Graphics gr,
            IChartWindowCoordinatesConverter converter,
            float xLeft,
            float width,
            double step,
            double runningMax,
            double midPrice,
            double rangeAbsolute,
            DomLevel[] levels)
        {
            if (levels == null) return;

            float halfStep = (float)(step / 2.0);

            for (int i = 0; i < levels.Length; i++)
            {
                var lvl = levels[i];
                if (lvl.Size <= 0) continue;

                if (Math.Abs(lvl.Price - midPrice) > rangeAbsolute) continue;

                Color color = HeatColor(lvl.Size, runningMax);
                if (color.A == 0) continue;

                float yTop = (float)converter.GetChartY(lvl.Price + halfStep);
                float yBottom = (float)converter.GetChartY(lvl.Price - halfStep);
                if (yBottom < yTop)
                {
                    float tmp = yTop; yTop = yBottom; yBottom = tmp;
                }

                float h = yBottom - yTop;
                if (h < 1f) h = 1f;

                using (var brush = new SolidBrush(color))
                    gr.FillRectangle(brush, xLeft, yTop, width, h);
            }
        }

        private void DrawHistoricalBubbles(
            Graphics gr,
            IChartWindowCoordinatesConverter converter,
            float chartRightX,
            float top,
            float height)
        {
            if (!ShowHistoricalBubbles) return;

            HistoricalBubble[] snapshot;
            lock (stateLock)
            {
                snapshot = historicalBubbles.ToArray();
            }

            if (snapshot.Length == 0) return;

            float clientLeft = 0f;
            try
            {
                var mainWindow = this.CurrentChart?.MainWindow;
                if (mainWindow != null)
                    clientLeft = mainWindow.ClientRectangle.Left;
            }
            catch { /* chart not ready */ }

            float clipLeft = Math.Min(0f, clientLeft);
            float clipWidth = chartRightX - clipLeft;
            if (clipWidth <= 0) return;

            var clipState = gr.Save();
            try
            {
                gr.SetClip(new RectangleF(clipLeft, top, clipWidth, height));

                using (var volumeFont = new Font("Arial", 8f, FontStyle.Bold))
                using (var volumeBrush = new SolidBrush(VolumeTextColor))
                using (var outlinePen = new Pen(Color.FromArgb(220, Color.White), 1f))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    float maxRadius = MaxRadius > 0 ? MaxRadius : 50;
                    for (int i = 0; i < snapshot.Length; i++)
                    {
                        var bubble = snapshot[i];
                        float x = (float)converter.GetChartX(bubble.TimeLeft);
                        // A chart bal széle nem mindig 0 (pl. árskála) — ne vágjuk le tévesen.
                        if (x + maxRadius < clientLeft || x > chartRightX) continue;

                        float y = (float)converter.GetChartY(bubble.Price);
                        DrawBubbleAt(gr, x, y, bubble.Delta, bubble.Volume, volumeFont, volumeBrush, outlinePen, sf, HistoricalPosColor, HistoricalNegColor);
                    }
                }
            }
            finally
            {
                gr.Restore(clipState);
            }
        }

        private void DrawBubbles(Graphics gr, IChartWindowCoordinatesConverter converter, float tapeLeftX, float tapeRightX)
        {
            long now = clock.ElapsedMilliseconds;

            TapeBubble[] snapshot;
            lock (stateLock)
            {
                snapshot = tapeBubbles.ToArray();
            }

            using (var volumeFont = new Font("Arial", 8f, FontStyle.Bold))
            using (var volumeBrush = new SolidBrush(VolumeTextColor))
            using (var outlinePen = new Pen(Color.FromArgb(220, Color.White), 1f))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                foreach (var bubble in snapshot)
                {
                    double elapsedSec = (now - bubble.SpawnMs) / 1000.0;
                    float x = tapeLeftX + (float)(elapsedSec * TapeSpeedPxPerSec);
                    if (x < tapeLeftX || x > tapeRightX) continue;

                    float y = (float)converter.GetChartY(bubble.Price);
                    DrawBubbleAt(gr, x, y, bubble.Delta, bubble.Volume, volumeFont, volumeBrush, outlinePen, sf);
                }
            }
        }

        private void DrawBubbleAt(
            Graphics gr,
            float x,
            float y,
            double delta,
            double volume,
            Font volumeFont,
            Brush volumeBrush,
            Pen outlinePen,
            StringFormat sf,
            Color? posColor = null,
            Color? negColor = null)
        {
            float radius = 8f + (float)Math.Abs(delta);
            if (radius > MaxRadius) radius = MaxRadius;

            Color bubbleColor = delta > 0
                ? (posColor ?? PosColor)
                : (negColor ?? NegColor);
            using (var b = new SolidBrush(bubbleColor))
                gr.FillEllipse(b, x - radius, y - radius, radius * 2, radius * 2);

            gr.DrawEllipse(outlinePen, x - radius, y - radius, radius * 2, radius * 2);

            if (ShowVolumeText && volume > 0)
            {
                string text = FormatVolume(volume);
                gr.DrawString(text, volumeFont, volumeBrush, x, y, sf);
            }
        }

        private static string FormatVolume(double v)
        {
            if (v >= 10000) return (v / 1000.0).ToString("0") + "K";
            if (v >= 1000) return (v / 1000.0).ToString("0.#") + "K";
            return ((long)Math.Round(v)).ToString();
        }

        // --- Price Targets (chart drawing → SL/TP ticks) ---

        private void SubscribeChartDrawings()
        {
            if (!PriceTargetsFeatureEnabled) return;
            if (!showPriceTargetsTicks && !showPriceTargetsDirectionDebug) return;

            var chart = this.CurrentChart;
            if (chart?.Drawings == null) return;

            chart.Drawings.Added += OnChartDrawingChanged;
            chart.Drawings.Moved += OnChartDrawingChanged;
            chart.Drawings.Removed += OnChartDrawingChanged;
        }

        private void UnsubscribeChartDrawings()
        {
            var chart = this.CurrentChart;
            if (chart?.Drawings == null) return;

            chart.Drawings.Added -= OnChartDrawingChanged;
            chart.Drawings.Moved -= OnChartDrawingChanged;
            chart.Drawings.Removed -= OnChartDrawingChanged;
        }

        private void OnChartDrawingChanged(DrawingEventArgs e)
        {
            try { this.CurrentChart?.RedrawBuffer(); }
            catch { }
        }

        private void DrawPriceTargetsTickLabel(PaintChartEventArgs args)
        {
            if (!PriceTargetsFeatureEnabled) return;
            if (!showPriceTargetsTicks && !showPriceTargetsDirectionDebug) return;

            if (!TryGetChartOverlayRectangle(out Rectangle overlayRect))
                overlayRect = args.Rectangle;

            var gr = args.Graphics;
            var prevSmoothing = gr.SmoothingMode;
            gr.SmoothingMode = SmoothingMode.AntiAlias;

            try
            {
                if (showPriceTargetsDirectionDebug)
                {
                    if (TryGetLatestPriceTargetsDrawing(out IDrawing debugDrawing))
                        DrawPriceTargetsDirectionDebugPanel(gr, overlayRect, debugDrawing);
                    else
                        DrawPriceTargetsDebugStatus(gr, overlayRect, "Debug ON — nincs PriceTargets rajz a charton");
                }

                if (!showPriceTargetsTicks) return;
                if (!TryGetLatestPriceTargetsInfo(out PriceTargetsInfo info)) return;

                string text = BuildPriceTargetsLabelText(info);
                using (var font = new Font("Segoe UI", 10f, FontStyle.Bold))
                using (var brush = new SolidBrush(priceTargetsLabelColor))
                using (var format = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Far
                })
                {
                    float y = overlayRect.Bottom - 8f;
                    if (showPriceTargetsDirectionDebug)
                        y -= 140f;
                    gr.DrawString(text, font, brush, overlayRect.Left + overlayRect.Width / 2f, y, format);
                }
            }
            finally
            {
                gr.SmoothingMode = prevSmoothing;
            }
        }

        private bool TryGetChartOverlayRectangle(out Rectangle rect)
        {
            rect = default;
            var mainWindow = this.CurrentChart?.MainWindow;
            if (mainWindow == null) return false;
            rect = mainWindow.ClientRectangle;
            return rect.Width > 0 && rect.Height > 0;
        }

        private static void DrawPriceTargetsDebugStatus(Graphics gr, Rectangle overlayRect, string message)
        {
            using (var font = new Font("Consolas", 9f, FontStyle.Bold))
            using (var brush = new SolidBrush(Color.FromArgb(255, 255, 200, 80)))
            using (var bgBrush = new SolidBrush(Color.FromArgb(200, 30, 30, 30)))
            {
                var size = gr.MeasureString(message, font);
                float w = size.Width + 12f;
                float h = size.Height + 8f;
                float x = overlayRect.Left + 6f;
                float y = overlayRect.Bottom - h - 6f;
                gr.FillRectangle(bgBrush, x, y, w, h);
                gr.DrawString(message, font, brush, x + 4f, y + 2f);
            }
        }

        private void DrawPriceTargetsDirectionDebugPanel(Graphics gr, Rectangle overlayRect, IDrawing drawing)
        {
            double tickSize = GetChartTickSize();
            var allLines = CollectPriceTargetsDirectionDebugLines(drawing, tickSize);
            if (allLines.Count == 0)
            {
                DrawPriceTargetsDebugStatus(gr, overlayRect, "Debug ON — üres reflection dump");
                return;
            }

            string signature = string.Join("\n", allLines);
            if (!string.Equals(signature, lastPriceTargetsDebugSignature, StringComparison.Ordinal))
            {
                lastPriceTargetsDebugSignature = signature;
                TryWritePriceTargetsDebugLog(signature);
            }

            var lines = new List<string>();
            const int maxChartLines = 24;
            for (int i = 0; i < allLines.Count && lines.Count < maxChartLines; i++)
                lines.Add(allLines[i]);
            if (allLines.Count > maxChartLines)
                lines.Add($"... +{allLines.Count - maxChartLines} sor a log fájlban");

            using (var font = new Font("Consolas", 8f, FontStyle.Regular))
            using (var brush = new SolidBrush(Color.FromArgb(230, 255, 220, 120)))
            using (var bgBrush = new SolidBrush(Color.FromArgb(200, 20, 20, 20)))
            {
                float lineHeight = font.GetHeight(gr) + 1f;
                float maxWidth = 0f;
                foreach (string line in lines)
                {
                    float w = gr.MeasureString(line, font).Width;
                    if (w > maxWidth) maxWidth = w;
                }

                float panelHeight = lines.Count * lineHeight + 6f;
                float panelWidth = Math.Min(maxWidth + 10f, overlayRect.Width - 12f);
                float x = overlayRect.Left + 6f;
                float y = overlayRect.Bottom - panelHeight - 6f;
                gr.FillRectangle(bgBrush, x, y, panelWidth, panelHeight);

                float textY = y + 3f;
                foreach (string line in lines)
                {
                    gr.DrawString(line, font, brush, x + 4f, textY);
                    textY += lineHeight;
                }
            }
        }

        private static void TryWritePriceTargetsDebugLog(string content)
        {
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Quantower", "VolaBubbles");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "price-targets-direction-debug.txt");
                var sb = new StringBuilder();
                sb.AppendLine($"--- {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} ---");
                sb.AppendLine(content);
                sb.AppendLine();
                File.WriteAllText(path, sb.ToString());
            }
            catch { }
        }

        private List<string> CollectPriceTargetsDirectionDebugLines(IDrawing drawing, double tickSize)
        {
            var lines = new List<string>();
            if (drawing == null) return lines;

            lines.Add("=== UI 'Tool mode' => ToolMode / PriceTargetsMode ===");
            foreach (string key in new[] { "ToolMode", "PriceTargetsMode", "BracketsMode" })
            {
                if (TryFindDrawingMemberAny(drawing, key, out object value, out string path, 0))
                    lines.Add($"[TOOL MODE?] {path} = {FormatDirectionDebugValue(value)}");
                else
                    lines.Add($"[TOOL MODE?] {key} => (not found)");
            }

            lines.Add($"Type: {drawing.GetType().Name}");
            lines.Add($"FullName: {drawing.GetType().FullName}");

            for (int i = 0; i < 16; i++)
            {
                try
                {
                    var point = drawing.GetPoint(i);
                    lines.Add($"GetPoint({i}): {point.Item1:yyyy-MM-dd HH:mm:ss} @ {point.Item2:0.#####}");
                }
                catch { break; }
            }

            var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
            WalkObjectForDirectionDebug(drawing, "root", 0, visited, lines);

            foreach (string propName in DirectionDebugPropertyNames)
            {
                if (TryFindDrawingMemberAny(drawing, propName, out object value, out string path, 0))
                    lines.Add($"[FIND] {path} = {FormatDirectionDebugValue(value)}");
            }

            AppendDirectionResolutionDebug(drawing, tickSize, lines);
            return lines;
        }

        private static void WalkObjectForDirectionDebug(
            object obj,
            string path,
            int depth,
            HashSet<object> visited,
            List<string> lines)
        {
            if (obj == null || depth > 4) return;
            if (!visited.Add(obj)) return;

            const BindingFlags flags = DrawingMemberFlags;

            foreach (var member in GetInspectableMembers(obj.GetType(), flags))
            {
                object raw;
                try { raw = member.GetValue(obj); }
                catch { continue; }

                string memberPath = string.IsNullOrEmpty(path) ? member.Name : $"{path}.{member.Name}";
                bool nameRelevant = IsDirectionRelevantMemberName(member.Name);
                bool valueRelevant = IsDirectionRelevantLeafValue(raw);

                if ((nameRelevant || valueRelevant) && raw != null && !ShouldRecurseIntoProperty(member.MemberType))
                    lines.Add($"{memberPath} = {FormatDirectionDebugValue(raw)} [{member.MemberType.Name}]");

                if (ShouldSkipDrawingReflectionBranch(member.MemberType))
                    continue;

                if (depth < 4 && raw != null && ShouldRecurseIntoProperty(member.MemberType))
                    WalkObjectForDirectionDebug(raw, memberPath, depth + 1, visited, lines);
            }
        }

        private readonly struct InspectableMember
        {
            public string Name { get; }
            public Type MemberType { get; }
            private readonly PropertyInfo prop;
            private readonly FieldInfo field;

            public InspectableMember(PropertyInfo p)
            {
                Name = p.Name;
                MemberType = p.PropertyType;
                prop = p;
                field = null;
            }

            public InspectableMember(FieldInfo f)
            {
                Name = f.Name;
                MemberType = f.FieldType;
                prop = null;
                field = f;
            }

            public object GetValue(object target)
            {
                if (prop != null) return prop.GetValue(target);
                return field.GetValue(target);
            }
        }

        private static IEnumerable<InspectableMember> GetInspectableMembers(Type type, BindingFlags flags)
        {
            foreach (var prop in type.GetProperties(flags))
            {
                if (prop.GetIndexParameters().Length > 0) continue;
                yield return new InspectableMember(prop);
            }

            foreach (var field in type.GetFields(flags))
                yield return new InspectableMember(field);
        }

        private static bool IsDirectionRelevantMemberName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            for (int i = 0; i < DirectionDebugNameKeywords.Length; i++)
            {
                if (name.IndexOf(DirectionDebugNameKeywords[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static bool IsDirectionRelevantLeafValue(object raw)
        {
            if (raw == null) return false;
            if (raw is bool || raw is Enum) return true;

            if (raw is string s)
            {
                return s.IndexOf("Long", StringComparison.OrdinalIgnoreCase) >= 0
                    || s.IndexOf("Short", StringComparison.OrdinalIgnoreCase) >= 0
                    || s.IndexOf("Buy", StringComparison.OrdinalIgnoreCase) >= 0
                    || s.IndexOf("Sell", StringComparison.OrdinalIgnoreCase) >= 0;
            }

            return false;
        }

        private static string FormatDirectionDebugValue(object raw)
        {
            if (raw == null) return "null";
            if (raw is Enum e)
            {
                try { return $"{e} ({Convert.ToInt32(e)})"; }
                catch { return e.ToString(); }
            }
            if (raw is double d) return d.ToString("0.#####");
            if (raw is float f) return f.ToString("0.#####");
            if (raw is decimal m) return m.ToString("0.#####");
            return raw.ToString();
        }

        private static bool TryFindDrawingMemberAny(
            object root,
            string name,
            out object value,
            out string path,
            int depth)
        {
            value = null;
            path = null;
            if (root == null || depth > 4) return false;

            const BindingFlags flags = DrawingMemberFlags;
            foreach (var member in GetInspectableMembers(root.GetType(), flags))
            {
                object raw;
                try { raw = member.GetValue(root); }
                catch { continue; }

                string memberPath = member.Name;
                if (member.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && raw != null)
                {
                    value = raw;
                    path = memberPath;
                    return true;
                }

                if (ShouldSkipDrawingReflectionBranch(member.MemberType))
                    continue;

                if (depth < 4 && raw != null && ShouldRecurseIntoProperty(member.MemberType))
                {
                    if (TryFindDrawingMemberAny(raw, name, out value, out string nestedPath, depth + 1))
                    {
                        path = memberPath + "." + nestedPath;
                        return true;
                    }
                }
            }

            return false;
        }

        private static void AppendDirectionResolutionDebug(IDrawing drawing, double tickSize, List<string> lines)
        {
            TryFindDrawingNumericDeep(drawing, "OpenPrice", out double openPrice);
            if (openPrice <= 0)
                TryFindDrawingNumericDeep(drawing, "EntryPrice", out openPrice);
            TryFindDrawingNumericDeep(drawing, "StopLoss", out double stopLoss);
            TryFindDrawingNumericDeep(drawing, "TakeProfit", out double takeProfit);
            TryFindDrawingNumericDeep(drawing, "TicksLeft", out double ticksLeft);
            TryFindDrawingNumericDeep(drawing, "TicksRight", out double ticksRight);

            lines.Add($"--- Prices: Open={openPrice:0.#####} SL={stopLoss:0.#####} TP={takeProfit:0.#####} ---");
            lines.Add($"--- Ticks: Left={ticksLeft:0.##} Right={ticksRight:0.##} ---");

            if (TryFindDrawingToolModeIsShort(drawing, out bool toolModeShort))
                lines.Add($"TryFindDrawingToolModeIsShort (ToolMode/PriceTargetsMode) => {(toolModeShort ? "SHORT" : "LONG")}");
            else
                lines.Add("TryFindDrawingToolModeIsShort => (not found)");

            foreach (string modeName in new[] { "ToolMode", "PriceTargetsMode", "BracketsMode", "Mode", "Direction", "ModeValue", "ToolSide", "PositionSide" })
            {
                if (TryFindDrawingModeIsShort(drawing, modeName, out bool modeShort))
                    lines.Add($"TryFindDrawingModeIsShort({modeName}) => {(modeShort ? "SHORT" : "LONG")}");
                else
                    lines.Add($"TryFindDrawingModeIsShort({modeName}) => (not found)");
            }

            if (TryFindDrawingSideIsShort(drawing, out bool sideShort))
                lines.Add($"TryFindDrawingSideIsShort => {(sideShort ? "SHORT" : "LONG")}");
            else
                lines.Add("TryFindDrawingSideIsShort => (not found)");

            if (TryFindDrawingBoolDeep(drawing, "ShortMode", out bool shortMode))
                lines.Add($"ShortMode => {shortMode}");
            else
                lines.Add("ShortMode => (not found)");

            double entry = openPrice;
            EnsureEntryPrice(drawing, tickSize, stopLoss, takeProfit, ref entry);
            ResolvePriceTargetsIsShort(drawing, entry, stopLoss, takeProfit, tickSize, out bool resolvedShort);
            lines.Add($"EnsureEntryPrice => {entry:0.#####}");
            lines.Add($"=> FINAL ResolvedIsShort: {(resolvedShort ? "SHORT" : "LONG")}");

            if (TryGetNativePriceTargetTicks(drawing, out int slTicks, out int tpTicks, out double nativeEntry))
                lines.Add($"NativeTicks: SL={slTicks} TP={tpTicks} Entry={nativeEntry:0.#####}");
            else
                lines.Add("NativeTicks: (not available)");
        }

        private sealed class ReferenceEqualityComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceEqualityComparer Instance = new ReferenceEqualityComparer();
            public new bool Equals(object x, object y) => ReferenceEquals(x, y);
            public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
        }

        private string BuildPriceTargetsLabelText(PriceTargetsInfo info)
        {
            var parts = new List<string>
            {
                $"SL: {info.SlTicks} ticks",
                $"TP: {info.TpTicks} ticks"
            };

            if (info.SlTicks > 0 && info.TpTicks > 0)
            {
                // Reward/Risk = TP tick távolság / SL tick távolság
                double rr = info.TpTicks / (double)info.SlTicks;
                parts.Add($"RR (TP/SL): {rr:0.##}");
            }

            if (positionRiskAmount > 0 && info.SlTicks > 0 &&
                TryCalculateMaxPositionSize(info, out double contracts))
            {
                double lotStep = this.Symbol?.LotStep > 0 ? this.Symbol.LotStep : 1.0;
                parts.Add($"Size: {FormatContractSize(contracts, lotStep)}");
            }

            return string.Join("  |  ", parts);
        }

        private bool TryCalculateMaxPositionSize(PriceTargetsInfo info, out double contracts)
        {
            contracts = 0;
            var symbol = this.Symbol;
            if (symbol == null || info.SlTicks <= 0) return false;

            double entryPrice = info.EntryPrice > 0 ? info.EntryPrice : GetCurrentMidPrice();
            if (entryPrice <= 0) return false;

            double tickCost;
            try { tickCost = symbol.GetTickCost(entryPrice); }
            catch { return false; }

            if (tickCost <= 0) return false;

            double riskPerContract = info.SlTicks * tickCost;
            if (riskPerContract <= 0) return false;

            double raw = positionRiskAmount / riskPerContract;
            double lotStep = symbol.LotStep > 0 ? symbol.LotStep : 1.0;
            contracts = Math.Floor(raw / lotStep) * lotStep;

            if (symbol.MaxLot > 0 && contracts > symbol.MaxLot)
                contracts = Math.Floor(symbol.MaxLot / lotStep) * lotStep;

            if (contracts <= 0) return false;
            if (symbol.MinLot > 0 && contracts < symbol.MinLot)
                return false;

            return true;
        }

        private static string FormatContractSize(double contracts, double lotStep)
        {
            if (contracts <= 0) return "0";

            if (lotStep >= 1)
                return ((long)Math.Round(contracts)).ToString();

            int decimals = 0;
            double step = lotStep;
            while (step < 1 && decimals < 4)
            {
                step *= 10;
                decimals++;
            }

            return contracts.ToString("0." + new string('#', Math.Max(1, decimals)));
        }

        private bool TryGetLatestPriceTargetsInfo(out PriceTargetsInfo info)
        {
            info = default;

            if (!TryGetLatestPriceTargetsDrawing(out IDrawing latest))
                return false;

            double tickSize = GetChartTickSize();
            if (tickSize <= 0) return false;

            if (!TryGetPriceTargetsInfo(latest, tickSize, out info))
                return false;

            info.IsValid = info.SlTicks > 0 || info.TpTicks > 0;
            return info.IsValid;
        }

        private bool TryGetLatestPriceTargetsDrawing(out IDrawing drawing)
        {
            drawing = null;

            var chart = this.CurrentChart;
            if (chart?.Drawings == null || this.Symbol == null) return false;

            List<IDrawing> drawings;
            try { drawings = chart.Drawings.GetAll(this.Symbol); }
            catch { return false; }

            if (drawings == null || drawings.Count == 0) return false;

            DateTime latestAnchor = DateTime.MinValue;
            IDrawing fallback = null;

            for (int i = 0; i < drawings.Count; i++)
            {
                var candidate = drawings[i];
                if (candidate == null || candidate.Type != DrawingType.PriceTargets) continue;

                fallback = candidate;
                if (!TryGetDrawingAnchorTime(candidate, out DateTime anchor)) continue;
                if (anchor > latestAnchor)
                {
                    latestAnchor = anchor;
                    drawing = candidate;
                }
            }

            if (drawing == null)
                drawing = fallback;

            return drawing != null;
        }

        private static bool TryGetDrawingAnchorTime(IDrawing drawing, out DateTime anchor)
        {
            anchor = DateTime.MinValue;
            for (int i = 0; i < 16; i++)
            {
                try
                {
                    var point = drawing.GetPoint(i);
                    if (point.Item1 > anchor)
                        anchor = point.Item1;
                }
                catch
                {
                    break;
                }
            }

            return anchor > DateTime.MinValue;
        }

        private bool TryGetPriceTargetsInfo(IDrawing drawing, double tickSize, out PriceTargetsInfo info)
        {
            info = default;

            if (TryGetNativePriceTargetTicks(drawing, out int slTicks, out int tpTicks, out double entryFromNative))
            {
                info.SlTicks = slTicks;
                info.TpTicks = tpTicks;
                info.EntryPrice = entryFromNative;
                return slTicks > 0 || tpTicks > 0;
            }

            if (!TryResolvePriceTargetsLevels(drawing, tickSize, out double entry, out double slPrice, out double tpPrice))
                return false;

            info.EntryPrice = entry;
            info.SlTicks = PriceDistanceToTicks(entry, slPrice, tickSize);
            info.TpTicks = PriceDistanceToTicks(entry, tpPrice, tickSize);
            return info.SlTicks > 0 || info.TpTicks > 0;
        }

        // Quantower Price Targets: TicksLeft/TicksRight — csak a rajz modelljén (ne HistoryItem.TicksLeft!).
        private static bool TryGetNativePriceTargetTicks(
            IDrawing drawing,
            out int slTicks,
            out int tpTicks,
            out double entryPrice)
        {
            slTicks = 0;
            tpTicks = 0;
            entryPrice = 0;

            bool hasLeft = TryFindDrawingNumericDeep(drawing, "TicksLeft", out double left);
            bool hasRight = TryFindDrawingNumericDeep(drawing, "TicksRight", out double right);
            if (!hasLeft && !hasRight)
                return false;

            TryFindDrawingNumericDeep(drawing, "OpenPrice", out entryPrice);
            if (entryPrice <= 0)
                TryFindDrawingNumericDeep(drawing, "EntryPrice", out entryPrice);

            int leftTicks = hasLeft ? (int)Math.Round(left) : 0;
            int rightTicks = hasRight ? (int)Math.Round(right) : 0;

            if (TryFindDrawingToolModeIsShort(drawing, out bool isShort))
            {
                // Tool mode short: a zónák vizuálisan tükröződnek — SL/TP tick hozzárendelés csere.
                slTicks = isShort ? rightTicks : leftTicks;
                tpTicks = isShort ? leftTicks : rightTicks;
            }
            else
            {
                slTicks = leftTicks;
                tpTicks = rightTicks;
            }

            return slTicks > 0 && tpTicks > 0;
        }

        private int PriceDistanceToTicks(double price1, double price2, double tickSize)
        {
            if (this.Symbol != null)
            {
                try
                {
                    double ticks = this.Symbol.CalculateTicks(price1, price2);
                    return Math.Max(1, (int)Math.Round(Math.Abs(ticks), MidpointRounding.AwayFromZero));
                }
                catch { /* fallback */ }
            }

            if (tickSize <= 0) return 0;
            return Math.Max(1, (int)Math.Round(Math.Abs(price1 - price2) / tickSize, MidpointRounding.AwayFromZero));
        }

        private static bool TryResolvePriceTargetsLevels(
            IDrawing drawing,
            double tickSize,
            out double entry,
            out double slPrice,
            out double tpPrice)
        {
            entry = 0;
            slPrice = 0;
            tpPrice = 0;

            TryFindDrawingNumericDeep(drawing, "OpenPrice", out entry);
            if (entry <= 0)
                TryFindDrawingNumericDeep(drawing, "EntryPrice", out entry);

            bool hasSl = TryFindDrawingNumericDeep(drawing, "StopLoss", out slPrice);
            bool hasTp = TryFindDrawingNumericDeep(drawing, "TakeProfit", out tpPrice);

            if (hasSl && hasTp)
            {
                EnsureEntryPrice(drawing, tickSize, slPrice, tpPrice, ref entry);
                return entry > 0;
            }

            if (!TryCollectDistinctPointPrices(drawing, tickSize, out var prices) || prices.Count < 2)
                return false;

            prices.Sort();
            double low = prices[0];
            double high = prices[prices.Count - 1];
            double mid = prices.Count >= 3 ? prices[1] : (low + high) / 2.0;

            if (entry <= 0 || entry < low - tickSize * 0.5 || entry > high + tickSize * 0.5)
                entry = mid;

            if (hasSl && hasTp)
                return entry > 0;

            ResolvePriceTargetsIsShort(drawing, entry, slPrice, tpPrice, tickSize, out bool isShort);

            if (isShort)
            {
                slPrice = high;
                tpPrice = low;
            }
            else
            {
                slPrice = low;
                tpPrice = high;
            }

            return entry > 0;
        }

        private static void EnsureEntryPrice(
            IDrawing drawing,
            double tickSize,
            double slPrice,
            double tpPrice,
            ref double entry)
        {
            if (entry > 0) return;

            if (TryCollectDistinctPointPrices(drawing, tickSize, out var prices) && prices.Count >= 3)
            {
                prices.Sort();
                entry = prices[1];
                return;
            }

            if (slPrice > 0 && tpPrice > 0 && Math.Abs(slPrice - tpPrice) > tickSize * 0.5)
                entry = (slPrice + tpPrice) / 2.0;
        }

        // UI "Tool mode" (LONG/SHORT) → reflection: ToolMode / PriceTargetsMode (Plugins DLL).
        private static void ResolvePriceTargetsIsShort(
            IDrawing drawing,
            double entry,
            double knownSlPrice,
            double knownTpPrice,
            double tickSize,
            out bool isShort)
        {
            isShort = false;

            if (TryFindDrawingToolModeIsShort(drawing, out isShort))
                return;

            foreach (string modeName in new[] { "Mode", "Direction", "ModeValue", "ToolSide", "PositionSide" })
            {
                if (TryFindDrawingModeIsShort(drawing, modeName, out isShort))
                    return;
            }

            if (TryFindDrawingBoolDeep(drawing, "ShortMode", out bool shortMode) && shortMode)
            {
                isShort = true;
                return;
            }

            if (TryFindDrawingSideIsShort(drawing, out isShort))
                return;

            if (knownSlPrice > 0 && entry > 0)
            {
                if (knownSlPrice > entry + tickSize * 0.5)
                {
                    isShort = true;
                    return;
                }

                if (knownSlPrice < entry - tickSize * 0.5)
                    return;
            }

            if (knownTpPrice > 0 && entry > 0)
            {
                if (knownTpPrice < entry - tickSize * 0.5)
                {
                    isShort = true;
                    return;
                }
            }
        }

        private static bool TryFindDrawingToolModeIsShort(object root, out bool isShort)
        {
            isShort = false;
            foreach (string modeName in new[] { "ToolMode", "PriceTargetsMode" })
            {
                if (TryFindDrawingModeIsShort(root, modeName, out isShort))
                    return true;
            }

            return false;
        }

        private static bool TryFindDrawingSideIsShort(object root, out bool isShort)
        {
            isShort = false;
            return TryFindDrawingMemberSideIsShort(root, "Side", out isShort, 0)
                || TryFindDrawingMemberSideIsShort(root, "PositionSide", out isShort, 0)
                || TryFindDrawingMemberSideIsShort(root, "ToolSide", out isShort, 0);
        }

        private static bool TryFindDrawingMemberSideIsShort(object root, string name, out bool isShort, int depth)
        {
            isShort = false;
            if (root == null || depth > 4) return false;

            var type = root.GetType();
            foreach (var prop in type.GetProperties(DrawingMemberFlags))
            {
                if (prop.GetIndexParameters().Length > 0) continue;

                try
                {
                    object raw = prop.GetValue(root);
                    if (raw == null) continue;

                    if (prop.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!IsDirectionSidePropertyAcceptable(type, depth))
                            continue;

                        if (TryParseSideIsShort(raw, out isShort))
                            return true;
                    }

                    if (ShouldSkipDrawingReflectionBranch(prop.PropertyType))
                        continue;

                    if (depth < 4 && raw != null && ShouldRecurseIntoProperty(prop.PropertyType))
                    {
                        if (TryFindDrawingMemberSideIsShort(raw, name, out isShort, depth + 1))
                            return true;
                    }
                }
                catch { }
            }

            return false;
        }

        private static bool IsDirectionSidePropertyAcceptable(Type ownerType, int depth)
        {
            if (depth <= 1) return true;
            return IsPreferredPriceTargetsOwner(ownerType, "Side");
        }

        private static bool TryFindDrawingModeIsShort(object root, string propertyName, out bool isShort)
        {
            isShort = false;
            return TryFindDrawingMemberModeIsShort(root, propertyName, out isShort, 0);
        }

        private static bool TryFindDrawingMemberModeIsShort(object root, string name, out bool isShort, int depth)
        {
            isShort = false;
            if (root == null || depth > 4) return false;

            foreach (var prop in root.GetType().GetProperties(DrawingMemberFlags))
            {
                if (prop.GetIndexParameters().Length > 0) continue;

                try
                {
                    object raw = prop.GetValue(root);
                    if (raw == null) continue;

                    if (prop.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                    {
                        if (TryParseModeIsShort(raw, out isShort))
                            return true;
                    }

                    if (ShouldSkipDrawingReflectionBranch(prop.PropertyType))
                        continue;

                    if (depth < 4 && ShouldRecurseIntoProperty(prop.PropertyType))
                    {
                        if (TryFindDrawingMemberModeIsShort(raw, name, out isShort, depth + 1))
                            return true;
                    }
                }
                catch { }
            }

            return false;
        }

        private static bool TryParseSideIsShort(object raw, out bool isShort)
        {
            isShort = false;
            if (raw is Side side)
            {
                isShort = side == Side.Sell;
                return true;
            }

            return TryParseModeIsShort(raw, out isShort);
        }

        private static bool TryParseModeIsShort(object raw, out bool isShort)
        {
            isShort = false;
            if (raw is bool b)
            {
                isShort = b;
                return true;
            }

            if (raw is int iv)
            {
                isShort = iv == 1;
                return true;
            }

            string name = raw.ToString();
            if (string.IsNullOrEmpty(name)) return false;

            if (name.IndexOf("Short", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Sell", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                isShort = true;
                return true;
            }

            if (name.IndexOf("Long", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Buy", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                isShort = false;
                return true;
            }

            return false;
        }

        private static bool ShouldRecurseIntoProperty(Type type)
        {
            if (ShouldSkipDrawingReflectionBranch(type))
                return false;
            if (type.IsPrimitive || type == typeof(string) || type == typeof(decimal) || type.IsEnum)
                return false;
            if (type.Namespace != null && type.Namespace.StartsWith("System", StringComparison.Ordinal))
                return false;
            return true;
        }

        private static bool ShouldSkipDrawingReflectionBranch(Type type)
        {
            if (type == null) return true;
            string full = type.FullName ?? type.Name;
            if (full.IndexOf("HistoryItem", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (full.IndexOf("IHistoryItem", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static bool IsPriceTargetsNumericProperty(string propertyName)
        {
            switch (propertyName.ToUpperInvariant())
            {
                case "TICKSLEFT":
                case "TICKSRIGHT":
                case "STOPLOSS":
                case "TAKEPROFIT":
                case "OPENPRICE":
                case "ENTRYPRICE":
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsPreferredPriceTargetsOwner(Type ownerType, string propertyName)
        {
            if (ownerType == null) return false;
            string name = ownerType.Name;
            if (name.IndexOf("PriceTarget", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (name.Equals("Model", StringComparison.OrdinalIgnoreCase)) return true;
            if (name.IndexOf("Drawing", StringComparison.OrdinalIgnoreCase) >= 0 &&
                name.IndexOf("History", StringComparison.OrdinalIgnoreCase) < 0) return true;

            if (IsDirectionPropertyName(propertyName))
            {
                if (name.IndexOf("Setting", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (name.IndexOf("Tool", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }

            return false;
        }

        private static bool IsDirectionPropertyName(string propertyName)
        {
            return propertyName.Equals("ToolMode", StringComparison.OrdinalIgnoreCase)
                || propertyName.Equals("PriceTargetsMode", StringComparison.OrdinalIgnoreCase)
                || propertyName.Equals("BracketsMode", StringComparison.OrdinalIgnoreCase)
                || propertyName.Equals("Mode", StringComparison.OrdinalIgnoreCase)
                || propertyName.Equals("Direction", StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryFindDrawingNumericDeep(object root, string name, out double value)
        {
            return TryFindDrawingMemberNumeric(root, name, out value, 0);
        }

        private static bool TryFindDrawingMemberNumeric(object root, string name, out double value, int depth)
        {
            value = 0;
            if (root == null || depth > 4) return false;

            foreach (var prop in root.GetType().GetProperties(DrawingMemberFlags))
            {
                if (prop.GetIndexParameters().Length > 0) continue;

                try
                {
                    object raw = prop.GetValue(root);
                    if (raw == null) continue;

                    if (prop.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                    {
                        if (IsPriceTargetsNumericProperty(name) &&
                            !IsPreferredPriceTargetsOwner(root.GetType(), name))
                            continue;

                        if (TryConvertToDouble(raw, out value) && value > 0)
                            return true;
                    }

                    if (ShouldSkipDrawingReflectionBranch(prop.PropertyType))
                        continue;

                    if (depth < 4 && ShouldRecurseIntoProperty(prop.PropertyType))
                    {
                        if (TryFindDrawingMemberNumeric(raw, name, out value, depth + 1))
                            return true;
                    }
                }
                catch { }
            }

            return false;
        }

        private static bool TryFindDrawingBoolDeep(object root, string name, out bool value)
        {
            value = false;
            return TryFindDrawingMemberBool(root, name, out value, 0);
        }

        private static bool TryFindDrawingMemberBool(object root, string name, out bool value, int depth)
        {
            value = false;
            if (root == null || depth > 4) return false;

            foreach (var prop in root.GetType().GetProperties(DrawingMemberFlags))
            {
                if (prop.GetIndexParameters().Length > 0) continue;

                try
                {
                    object raw = prop.GetValue(root);
                    if (raw == null) continue;

                    if (prop.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && raw is bool b)
                    {
                        value = b;
                        return true;
                    }

                    if (ShouldSkipDrawingReflectionBranch(prop.PropertyType))
                        continue;

                    if (depth < 4 && ShouldRecurseIntoProperty(prop.PropertyType))
                    {
                        if (TryFindDrawingMemberBool(raw, name, out value, depth + 1))
                            return true;
                    }
                }
                catch { }
            }

            return false;
        }

        private static bool TryConvertToDouble(object raw, out double value)
        {
            value = 0;
            if (raw == null) return false;

            switch (raw)
            {
                case double d:
                    value = d;
                    return true;
                case float f:
                    value = f;
                    return true;
                case decimal m:
                    value = (double)m;
                    return true;
                case int i:
                    value = i;
                    return true;
                case long l:
                    value = l;
                    return true;
                default:
                    return double.TryParse(
                        Convert.ToString(raw, System.Globalization.CultureInfo.InvariantCulture),
                        System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out value);
            }
        }

        private static bool TryCollectDistinctPointPrices(IDrawing drawing, double tickSize, out List<double> prices)
        {
            prices = new List<double>();
            var seen = new HashSet<long>();

            for (int i = 0; i < 16; i++)
            {
                try
                {
                    double price = drawing.GetPoint(i).Item2;
                    if (price <= 0) continue;

                    long key = (long)Math.Round(price / tickSize);
                    if (seen.Add(key))
                        prices.Add(price);
                }
                catch
                {
                    break;
                }
            }

            return prices.Count > 0;
        }

        private double GetChartTickSize()
        {
            var chart = this.CurrentChart;
            if (chart != null && chart.TickSize > 0)
                return chart.TickSize;

            if (this.Symbol != null && this.Symbol.TickSize > 0)
                return this.Symbol.TickSize;

            return GetActualStep();
        }

        // --- Open Order indikátor ---

        private void UpdateOpenOrderState(long now)
        {
            if (!ShowOpenOrderIndicator)
            {
                if (hasPendingLimitOrStopOrders) hasPendingLimitOrStopOrders = false;
                return;
            }

            if (now - lastOrderRefreshMs >= OrderRefreshIntervalMs)
            {
                RefreshPendingOrdersState();
                lastOrderRefreshMs = now;
            }

            int blinkInterval = OpenOrderBlinkIntervalMs > 0 ? OpenOrderBlinkIntervalMs : 1000;
            if (now - lastBlinkToggleMs >= blinkInterval)
            {
                openOrderBlinkVisible = !openOrderBlinkVisible;
                lastBlinkToggleMs = now;
            }
        }

        private void RefreshPendingOrdersState()
        {
            try
            {
                var accounts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                var orders = Core.Instance?.Orders;
                if (orders == null)
                {
                    accountsWithPendingOrders = Array.Empty<string>();
                    hasPendingLimitOrStopOrders = false;
                    return;
                }

                foreach (Order order in orders)
                {
                    if (order == null) continue;
                    if (!IsPendingStatus(order.Status.ToString())) continue;
                    if (!IsLimitOrStop(order.OrderTypeId)) continue;

                    string accountName = TryGetOrderAccountName(order);
                    if (!string.IsNullOrWhiteSpace(accountName))
                        accounts.Add(accountName);
                }

                var sorted = accounts.OrderBy(n => n).ToArray();
                accountsWithPendingOrders = sorted;
                hasPendingLimitOrStopOrders = sorted.Length > 0;
            }
            catch
            {
                // Core nem elérhető vagy átmeneti hiba — csendesen folytatjuk.
            }
        }

        private static string TryGetOrderAccountName(Order order)
        {
            try
            {
                object account = order.GetType().GetProperty("Account")?.GetValue(order);
                if (account == null) return "Unknown account";

                object name = account.GetType().GetProperty("Name")?.GetValue(account);
                return name?.ToString() ?? "Unknown account";
            }
            catch
            {
                return "Unknown account";
            }
        }

        private static bool IsPendingStatus(string status)
        {
            if (string.IsNullOrEmpty(status)) return false;

            string value = status.ToLowerInvariant();
            return value.Contains("open")
                || value.Contains("working")
                || value.Contains("pending")
                || value.Contains("placed")
                || value.Contains("new")
                || value.Contains("active");
        }

        private static bool IsLimitOrStop(string orderTypeId)
        {
            if (string.IsNullOrEmpty(orderTypeId)) return false;

            string value = orderTypeId.ToLowerInvariant();
            return value.Contains("limit") || value.Contains("stop");
        }

        private void DrawOpenOrderIndicator(PaintChartEventArgs args)
        {
            if (!ShowOpenOrderIndicator) return;
            if (!hasPendingLimitOrStopOrders) return;

            const int diameter = 16;
            const int margin = 8;

            int x = args.Rectangle.Right - diameter - margin;
            int y = args.Rectangle.Top + margin;

            var gr = args.Graphics;
            var prevSmoothing = gr.SmoothingMode;
            gr.SmoothingMode = SmoothingMode.AntiAlias;

            try
            {
                if (openOrderBlinkVisible)
                {
                    Color fill = OpenOrderIndicatorColor;
                    Color border = Color.FromArgb(
                        fill.A,
                        (int)(fill.R * 0.6),
                        (int)(fill.G * 0.6),
                        (int)(fill.B * 0.6));

                    using (var fillBrush = new SolidBrush(fill))
                    using (var borderPen = new Pen(border, 1f))
                    {
                        gr.FillEllipse(fillBrush, x, y, diameter, diameter);
                        gr.DrawEllipse(borderPen, x, y, diameter, diameter);
                    }
                }

                if (!OpenOrderShowAccountNames) return;

                var snapshot = accountsWithPendingOrders;
                if (snapshot == null || snapshot.Length == 0) return;

                string currentChartAccountName = this.CurrentChart?.Account?.Name;
                using (var regularFont = new Font("Segoe UI", 9f, FontStyle.Regular))
                using (var boldFont = new Font("Segoe UI", 9f, FontStyle.Bold))
                using (var textBrush = new SolidBrush(OpenOrderIndicatorColor))
                using (var format = new StringFormat { Alignment = StringAlignment.Far })
                {
                    float lineY = y + diameter + 4;
                    foreach (string accountName in snapshot)
                    {
                        Font font = string.Equals(accountName, currentChartAccountName, StringComparison.OrdinalIgnoreCase)
                            ? boldFont
                            : regularFont;

                        gr.DrawString(accountName, font, textBrush, x + diameter, lineY, format);
                        lineY += font.GetHeight(gr) + 2f;
                    }
                }
            }
            finally
            {
                gr.SmoothingMode = prevSmoothing;
            }
        }

        // --- Volume Profile POC (POC 1 & POC 2) ---

        // Karbantartja a profile-trade listát (rolling vagy fixed mód),
        // és időnként (PocComputeIntervalMs) újraszámolja a POC 1 / POC 2 árszinteket.
        // Hívás kontextusa: a meglévő stateLock alól.
        private void MaintainVolumeProfile(long now)
        {
            if (!IsVolumeProfileActive)
            {
                if (profileTrades.Count > 0) profileTrades.Clear();
                pocHasValue1 = false;
                pocHasValue2 = false;
                profileVolumeByPrice.Clear();
                profileMaxVolume = 0;
                profileVolumeValid = false;
                return;
            }

            int windowMin = VolumeProfileWindowMin > 0 ? VolumeProfileWindowMin : 30;
            long windowMs = (long)windowMin * 60_000L;

            if (VolumeProfileRolling)
            {
                long threshold = now - windowMs;
                profileTrades.RemoveAll(t => t.TimeMs < threshold);
            }
            else
            {
                // Fix időszakok: amikor egy teljes ablak letelt, kezdjük újra.
                if (profileWindowStartMs == long.MinValue / 2)
                    profileWindowStartMs = now;
                else if (now - profileWindowStartMs >= windowMs)
                {
                    profileTrades.Clear();
                    profileWindowStartMs = now;
                }
            }

            if (now - lastPocComputeMs >= PocComputeIntervalMs)
            {
                ComputeVolumeProfile();
                lastPocComputeMs = now;
            }
        }

        // A profileTrades-ből árszintenkénti volumen profilt épít; POC-kat is innen számolja.
        // Hívás kontextusa: a meglévő stateLock alól.
        private void ComputeVolumeProfile()
        {
            profileVolumeByPrice.Clear();
            profileMaxVolume = 0;
            profileVolumeValid = false;
            pocHasValue1 = false;
            pocHasValue2 = false;

            if (profileTrades.Count == 0)
                return;

            for (int i = 0; i < profileTrades.Count; i++)
            {
                var t = profileTrades[i];
                if (profileVolumeByPrice.TryGetValue(t.Price, out var v))
                    profileVolumeByPrice[t.Price] = v + t.Size;
                else
                    profileVolumeByPrice[t.Price] = t.Size;
            }

            if (profileVolumeByPrice.Count == 0)
                return;

            foreach (var kvp in profileVolumeByPrice)
            {
                if (kvp.Value > profileMaxVolume)
                    profileMaxVolume = kvp.Value;
            }

            profileVolumeValid = profileMaxVolume > 0;

            if (!ShowVolumeProfilePoc)
                return;

            double p1 = 0;
            double v1 = -1;
            foreach (var kvp in profileVolumeByPrice)
            {
                if (kvp.Value > v1)
                {
                    v1 = kvp.Value;
                    p1 = kvp.Key;
                }
            }

            pocPrice1 = p1;
            pocHasValue1 = v1 > 0;

            double step = GetActualStep();
            double minDist = step * Math.Max(0, Poc2MinDistanceTicks);

            double p2 = 0;
            double v2 = -1;
            foreach (var kvp in profileVolumeByPrice)
            {
                if (Math.Abs(kvp.Key - p1) < minDist) continue;
                if (kvp.Value > v2)
                {
                    v2 = kvp.Value;
                    p2 = kvp.Key;
                }
            }

            if (v2 > 0)
            {
                pocPrice2 = p2;
                pocHasValue2 = true;
            }
        }

        private void DrawMarketProfile(
            Graphics gr,
            IChartWindowCoordinatesConverter converter,
            float tapeLeftX,
            float tapeRightX)
        {
            if (!ShowMarketProfile) return;

            KeyValuePair<double, double>[] levels;
            double maxVol;
            lock (stateLock)
            {
                if (!profileVolumeValid || profileVolumeByPrice.Count == 0)
                    return;

                levels = profileVolumeByPrice.ToArray();
                maxVol = profileMaxVolume;
            }

            if (maxVol <= 0) return;

            double step = GetActualStep();
            if (step <= 0) step = 0.25;

            float halfStep = (float)(step / 2.0);
            float tapeWidth = tapeRightX - tapeLeftX;
            if (tapeWidth < 1f) return;

            double opacity = MarketProfileOpacity;
            if (opacity < 0) opacity = 0;
            if (opacity > 1) opacity = 1;

            int baseAlpha = MarketProfileColor.A;
            int alpha = (int)Math.Round(baseAlpha * opacity);
            if (alpha <= 0) return;
            if (alpha > 255) alpha = 255;

            var fillColor = Color.FromArgb(alpha, MarketProfileColor.R, MarketProfileColor.G, MarketProfileColor.B);

            var prevSmoothing = gr.SmoothingMode;
            gr.SmoothingMode = SmoothingMode.None;

            try
            {
                using (var brush = new SolidBrush(fillColor))
                {
                    for (int i = 0; i < levels.Length; i++)
                    {
                        double volume = levels[i].Value;
                        if (volume <= 0) continue;

                        double price = levels[i].Key;
                        float yTop = (float)converter.GetChartY(price + halfStep);
                        float yBottom = (float)converter.GetChartY(price - halfStep);
                        if (yBottom < yTop)
                        {
                            float tmp = yTop;
                            yTop = yBottom;
                            yBottom = tmp;
                        }

                        float h = yBottom - yTop;
                        if (h < 1f) h = 1f;

                        float barWidth = tapeWidth * (float)(volume / maxVol);
                        if (barWidth < 1f) continue;

                        gr.FillRectangle(brush, tapeLeftX, yTop, barWidth, h);
                    }
                }
            }
            finally
            {
                gr.SmoothingMode = prevSmoothing;
            }
        }

        private void DrawVolumeProfilePoc(
            Graphics gr,
            IChartWindowCoordinatesConverter converter,
            float tapeLeftX,
            float tapeRightX)
        {
            if (!ShowVolumeProfilePoc) return;

            // Snapshot a lock alatt, hogy ne legyen tearing a 64-bites double-ökön.
            double p1, p2;
            bool has1, has2;
            lock (stateLock)
            {
                p1 = pocPrice1;
                p2 = pocPrice2;
                has1 = pocHasValue1;
                has2 = pocHasValue2;
            }

            if (!has1 && !has2) return;

            using (var poc1Pen = new Pen(Poc1Color, 2.5f))
            using (var poc2Pen = new Pen(Poc2Color, 1.5f) { DashStyle = DashStyle.Dash })
            using (var labelFont = new Font("Arial", 8f, FontStyle.Bold))
            using (var labelBrush1 = new SolidBrush(Poc1Color))
            using (var labelBrush2 = new SolidBrush(Poc2Color))
            using (var labelFormat = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
            {
                if (has1 && p1 > 0)
                {
                    float y = (float)converter.GetChartY(p1);
                    gr.DrawLine(poc1Pen, tapeLeftX, y, tapeRightX, y);

                    if (ShowPocLabels)
                    {
                        string text = $"P1 {FormatPrice(p1)}";
                        gr.DrawString(text, labelFont, labelBrush1, tapeRightX - 4f, y, labelFormat);
                    }
                }

                if (has2 && p2 > 0)
                {
                    float y = (float)converter.GetChartY(p2);
                    gr.DrawLine(poc2Pen, tapeLeftX, y, tapeRightX, y);

                    if (ShowPocLabels)
                    {
                        string text = $"P2 {FormatPrice(p2)}";
                        gr.DrawString(text, labelFont, labelBrush2, tapeRightX - 4f, y, labelFormat);
                    }
                }
            }
        }

        private string FormatPrice(double price)
        {
            double step = GetActualStep();
            if (step >= 1) return price.ToString("0");
            if (step >= 0.1) return price.ToString("0.0");
            if (step >= 0.01) return price.ToString("0.00");
            if (step >= 0.001) return price.ToString("0.000");
            return price.ToString("0.0000");
        }

        // --- Háttér backfill (VP + historical bubbles) ---

        private void StartBackgroundBackfill()
        {
            bool vp = IsVolumeProfileActive && VolumeProfileBackfill;
            bool hist = ShowHistoricalBubbles && HistoricalBubbleBackfill;
            if (!vp && !hist) return;
            if (this.Symbol == null) return;

            var cts = new CancellationTokenSource();
            backfillCts = cts;

            Task.Run(() =>
            {
                try
                {
                    if (vp) BackfillVolumeProfile(cts.Token);
                    if (cts.IsCancellationRequested) return;
                    if (hist) BackfillHistoricalBubbles(cts.Token);
                }
                catch { /* csendesen, ha a vendor nem ad history-t */ }
                finally
                {
                    try { this.CurrentChart?.RedrawBuffer(); }
                    catch { }
                }
            }, cts.Token);
        }

        private void BackfillHistoricalBubbles(CancellationToken token)
        {
            if (token.IsCancellationRequested) return;

            int lookbackMin = HistoricalBubbleLookbackMin > 0 ? HistoricalBubbleLookbackMin : 60;
            DateTime nowUtc;
            try { nowUtc = Core.Instance?.TimeUtils?.DateTimeUtcNow ?? DateTime.UtcNow; }
            catch { nowUtc = DateTime.UtcNow; }
            DateTime fromUtc = nowUtc.AddMinutes(-lookbackMin);

            bool gotTicks = TryBackfillHistoricalBubblesFromTickHistory(fromUtc, token);
            if (token.IsCancellationRequested) return;

            if (!gotTicks)
                TryBackfillHistoricalBubblesFromChartBars(lookbackMin, token);

            lock (stateLock)
                TrimHistoricalBubbles();
        }

        private bool TryBackfillHistoricalBubblesFromTickHistory(DateTime fromUtc, CancellationToken token)
        {
            HistoricalData hist = null;
            try
            {
                var symbol = this.Symbol;
                if (symbol == null) return false;

                var historyType = symbol.HistoryType != default ? symbol.HistoryType : HistoryType.Last;

                // Jobb határ nélkül: a Quantower a realtime végéig tölti (megbízhatóbb, mint a szűk toUtc).
                hist = symbol.GetHistory(Period.TICK1, historyType, fromUtc);
                if (hist == null || hist.Count == 0) return false;

                var ticks = new List<(DateTime Time, double Price, double Size, AggressorFlag Agg)>(hist.Count);
                for (int i = 0; i < hist.Count; i++)
                {
                    if (token.IsCancellationRequested) return false;

                    var item = hist[i];
                    if (item == null) continue;

                    // A lookback ablakot a tick saját idejével szűrjük (bármilyen chart periódus mellett).
                    if (item.TimeLeft < fromUtc) continue;

                    DateTime time = item.TimeLeft;
                    double price = 0;
                    double size = 0;
                    var agg = AggressorFlag.NotSet;

                    if (item is HistoryItemLast tick)
                    {
                        price = tick.Price;
                        size = tick.Volume;
                        agg = tick.AggressorFlag;
                    }
                    else if (item is HistoryItemBar bar)
                    {
                        price = bar.Close;
                        size = bar.Volume;
                    }

                    if (price <= 0 || size <= 0) continue;
                    if (agg == AggressorFlag.NotSet) continue;

                    ticks.Add((time, GetRoundedPrice(price), size, agg));
                }

                if (ticks.Count == 0) return false;
                ticks.Sort((a, b) => a.Time.CompareTo(b.Time));

                lock (stateLock)
                {
                    BuildHistoricalBubblesFromTicks(ticks);
                }

                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                try { hist?.Dispose(); } catch { }
            }
        }

        private bool TryBackfillHistoricalBubblesFromChartBars(int lookbackMin, CancellationToken token)
        {
            try
            {
                var hd = this.HistoricalData;
                if (hd == null || hd.Count == 0) return false;

                // A chart TimeLeft időzónájában számoljuk az ablakot (ne UTC-vel keverjük).
                DateTime fromChart = hd[0].TimeLeft.AddMinutes(-lookbackMin);

                // HistoricalData[0] = legfrissebb, [Count-1] = legrégebbi.
                // A lookback határánál break — ne a legrégebbitől induljunk (az rögtön kilépne).
                var bars = new List<(DateTime Time, double Price, double Volume)>();
                for (int i = 0; i < hd.Count; i++)
                {
                    if (token.IsCancellationRequested) return false;

                    var item = hd[i];
                    if (item == null) continue;
                    if (item.TimeLeft < fromChart) break;

                    double price = 0;
                    double vol = 0;

                    if (item is HistoryItemBar bar)
                    {
                        price = bar.Close;
                        vol = bar.Volume;
                    }
                    else if (item is HistoryItemLast tick)
                    {
                        price = tick.Price;
                        vol = tick.Volume;
                    }

                    if (price <= 0 || vol <= 0) continue;
                    bars.Add((item.TimeLeft, GetRoundedPrice(price), vol));
                }

                if (bars.Count == 0) return false;
                bars.Sort((a, b) => a.Time.CompareTo(b.Time));

                lock (stateLock)
                {
                    foreach (var bar in bars)
                    {
                        // Bar fallback: nincs buy/sell bontás, delta = teljes volume (pozitív buborék).
                        AddHistoricalBubbleFromBucket(bar.Time, bar.Price, bar.Volume, bar.Volume);
                    }
                    TrimHistoricalBubbles();
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        // Tick history: ugyanaz a bucket logika, mint élőben (BucketMs + HistoricalDeltaThreshold).
        private void BuildHistoricalBubblesFromTicks(List<(DateTime Time, double Price, double Size, AggressorFlag Agg)> ticks)
        {
            if (ticks.Count == 0) return;

            int bucketMs = BucketMs > 0 ? BucketMs : 500;
            var bucketVolumes = new Dictionary<double, PriceLevelData>();
            DateTime bucketStart = ticks[0].Time;
            DateTime bucketAnchor = bucketStart;

            void FlushCurrentBucket()
            {
                foreach (var kvp in bucketVolumes)
                {
                    double delta = kvp.Value.BuyVolume - kvp.Value.SellVolume;
                    double volume = kvp.Value.BuyVolume + kvp.Value.SellVolume;
                    AddHistoricalBubbleFromBucket(bucketAnchor, kvp.Key, delta, volume);
                }
                bucketVolumes.Clear();
            }

            for (int i = 0; i < ticks.Count; i++)
            {
                var tick = ticks[i];
                if ((tick.Time - bucketStart).TotalMilliseconds >= bucketMs)
                {
                    FlushCurrentBucket();
                    bucketStart = tick.Time;
                    bucketAnchor = tick.Time;
                }

                if (!bucketVolumes.TryGetValue(tick.Price, out var pld))
                {
                    pld = new PriceLevelData();
                    bucketVolumes[tick.Price] = pld;
                }

                if (tick.Agg == AggressorFlag.Buy)
                    pld.BuyVolume += tick.Size;
                else
                    pld.SellVolume += tick.Size;
            }

            FlushCurrentBucket();
        }

        // --- VP Backfill (induló adatfeltöltés a profil ablakra) ---

        private void BackfillVolumeProfile(CancellationToken token)
        {
            if (token.IsCancellationRequested) return;

            int windowMin = VolumeProfileWindowMin > 0 ? VolumeProfileWindowMin : 30;
            DateTime nowUtc;
            try { nowUtc = Core.Instance?.TimeUtils?.DateTimeUtcNow ?? DateTime.UtcNow; }
            catch { nowUtc = DateTime.UtcNow; }
            DateTime fromUtc = nowUtc.AddMinutes(-windowMin);

            bool gotTicks = TryBackfillFromTickHistory(fromUtc, nowUtc, token);
            if (token.IsCancellationRequested) return;

            if (!gotTicks)
                TryBackfillFromChartBars(fromUtc, nowUtc, token);

            if (token.IsCancellationRequested) return;

            // Azonnal számoljunk POC-ot, hogy ne kelljen 250ms-ig várni rá.
            lock (stateLock)
            {
                ComputeVolumeProfile();
                lastPocComputeMs = clock.ElapsedMilliseconds;
            }
        }

        // Tick-szintű historikus adat lekérése (Period.TICK1). Ez a legpontosabb,
        // a vendor szolgáltatja a tényleges trade-eket árral és mérettel.
        private bool TryBackfillFromTickHistory(DateTime fromUtc, DateTime toUtc, CancellationToken token)
        {
            try
            {
                var symbol = this.Symbol;
                if (symbol == null) return false;

                HistoricalData hist = symbol.GetHistory(Period.TICK1, HistoryType.Last, fromUtc, toUtc);
                if (hist == null) return false;
                int count = hist.Count;
                if (count == 0) return false;

                long nowMs = clock.ElapsedMilliseconds;
                int added = 0;

                lock (stateLock)
                {
                    for (int i = 0; i < count; i++)
                    {
                        if (token.IsCancellationRequested) break;

                        var item = hist[i];
                        if (item == null) continue;

                        double price = 0;
                        double size = 0;

                        if (item is HistoryItemLast tick)
                        {
                            price = tick.Price;
                            size = tick.Volume;
                        }
                        else if (item is HistoryItemBar bar)
                        {
                            // Némelyik vendor TICK1 helyett degradál bar-ra; kezeljük le.
                            price = bar.Close;
                            size = bar.Volume;
                        }
                        else
                        {
                            continue;
                        }

                        if (price <= 0 || size <= 0) continue;

                        long ageMs = (long)(toUtc - item.TimeLeft).TotalMilliseconds;
                        if (ageMs < 0) ageMs = 0;
                        long timeMs = nowMs - ageMs;

                        profileTrades.Add(new ProfileTrade
                        {
                            TimeMs = timeMs,
                            Price = GetRoundedPrice(price),
                            Size = size
                        });
                        added++;
                    }
                }

                return added > 0;
            }
            catch
            {
                return false;
            }
        }

        // Fallback: ha tick-history nem érhető el, a chart aktuális bar-jaiból építünk
        // egy közelítő profilt. Ez kevésbé pontos (a bar teljes volumenét egyetlen árszintre
        // tesszük), de jobb mint a semmi.
        private bool TryBackfillFromChartBars(DateTime fromUtc, DateTime toUtc, CancellationToken token)
        {
            try
            {
                var hd = this.HistoricalData;
                if (hd == null || hd.Count == 0) return false;

                long nowMs = clock.ElapsedMilliseconds;
                int added = 0;

                lock (stateLock)
                {
                    // HistoricalData[0] = legfrissebb bar, [Count-1] = legrégebbi.
                    for (int i = 0; i < hd.Count; i++)
                    {
                        if (token.IsCancellationRequested) break;

                        var item = hd[i];
                        if (item == null) continue;
                        if (item.TimeLeft < fromUtc) break; // elértük az ablakot

                        double close = 0;
                        double vol = 0;

                        if (item is HistoryItemBar bar)
                        {
                            close = bar.Close;
                            vol = bar.Volume;
                        }
                        else if (item is HistoryItemLast tick)
                        {
                            close = tick.Price;
                            vol = tick.Volume;
                        }

                        if (close <= 0 || vol <= 0) continue;

                        long ageMs = (long)(toUtc - item.TimeLeft).TotalMilliseconds;
                        if (ageMs < 0) ageMs = 0;
                        long timeMs = nowMs - ageMs;

                        // Egyszerű közelítés: bar teljes volumenét a close áron könyveljük.
                        profileTrades.Add(new ProfileTrade
                        {
                            TimeMs = timeMs,
                            Price = GetRoundedPrice(close),
                            Size = vol
                        });
                        added++;
                    }
                }

                return added > 0;
            }
            catch
            {
                return false;
            }
        }

        // --- MTF 3MA ---

        private void InitMtf3Ma()
        {
            DisposeMtf3Ma();

            if (!ShowMtf3Ma)
                return;

            ma1 = Core.Instance.Indicators.BuiltIn.MA(Ma1Period, SourcePrice, Ma1Mode);
            ma2 = Core.Instance.Indicators.BuiltIn.MA(Ma2Period, SourcePrice, Ma2Mode);
            ma3 = Core.Instance.Indicators.BuiltIn.MA(Ma3Period, SourcePrice, Ma3Mode);

            AddIndicator(ma1);
            AddIndicator(ma2);
            AddIndicator(ma3);

            if (MtfConfirmation)
                InitMtfOverlay();

            ApplyMtfLineAppearance();
        }

        private void UpdateMtf3Ma()
        {
            if (!ShowMtf3Ma || ma1 == null || ma2 == null || ma3 == null)
            {
                ClearMtfLineValues();
                return;
            }

            var v1 = ma1.GetValue();
            var v2 = ma2.GetValue();
            var v3 = ma3.GetValue();

            SetValue(v1, 0);
            SetValue(v2, 1);
            SetValue(v3, 2);

            UpdateMtfValues();

            var valuesAreFinite = IsFinite(v1) && IsFinite(v2) && IsFinite(v3);
            var (minPeriodLine, maxPeriodLine) = GetMinMaxPeriodLineIndices();

            var shouldShowCloud = FillMinMax && valuesAreFinite && minPeriodLine != maxPeriodLine;
            UpdateMinMaxCloud(minPeriodLine, maxPeriodLine, shouldShowCloud);
        }

        private void DisposeMtf3Ma()
        {
            DisposeCurrentMaIndicators();
            DisposeMtfResources();

            if (minMaxCloudActive && activeCloudLine1 >= 0 && activeCloudLine2 >= 0)
                EndCloud(activeCloudLine1, activeCloudLine2, Color.Empty);

            minMaxCloudActive = false;
            activeCloudLine1 = -1;
            activeCloudLine2 = -1;
        }

        private void ClearMtfLineValues()
        {
            SetValue(double.NaN, 0);
            SetValue(double.NaN, 1);
            SetValue(double.NaN, 2);
            SetValue(double.NaN, 3);
            SetValue(double.NaN, 4);
        }

        private void PaintMtfRoundLevels(PaintChartEventArgs args)
        {
            if (!ShowRoundLevels || LevelStep <= 0 || LevelsAboveBelow <= 0)
                return;

            // MainWindow-t használunk (Windows[index] a v1.147-ben lehet null / NRE).
            var window = CurrentChart?.MainWindow;
            if (window == null)
                return;

            // Ha a paint nem a főablakra jön, ne rajzoljunk a volume panelre.
            try
            {
                var windows = CurrentChart?.Windows;
                if (windows != null && args != null && args.WindowIndex >= 0 && args.WindowIndex < windows.Length)
                {
                    var paintWindow = windows[args.WindowIndex];
                    if (paintWindow != null && !paintWindow.IsMainWindow)
                        return;
                }
            }
            catch { }

            var graphics = args?.Graphics;
            var converter = window.CoordinatesConverter;
            if (graphics == null || converter == null)
                return;

            double price = ResolveRoundLevelPrice();
            if (!IsFinite(price) || price <= 0)
                return;

            var step = (double)LevelStep;
            var baseBelow = Math.Floor(price / step) * step;
            var baseAbove = baseBelow + step;

            var clipRect = window.ClientRectangle;
            if (clipRect.Width <= 0 || clipRect.Height <= 0)
                clipRect = args.Rectangle;

            var left = clipRect.Left;
            var right = clipRect.Right;

            var previousClip = graphics.ClipBounds;
            graphics.SetClip(clipRect);

            using var pen = new Pen(LevelColor, Math.Max(1, LevelWidth));

            for (var i = 0; i < LevelsAboveBelow; i++)
            {
                DrawMtfLevelLine(graphics, converter, pen, left, right, baseBelow - i * step);
                DrawMtfLevelLine(graphics, converter, pen, left, right, baseAbove + i * step);
            }

            graphics.SetClip(previousClip);
        }

        private double ResolveRoundLevelPrice()
        {
            try
            {
                double close = GetPrice(PriceType.Close);
                if (IsFinite(close) && close > 0)
                    return close;
            }
            catch { }

            try
            {
                var hd = ResolveActiveHistory();
                if (hd != null && hd.Count > 0)
                {
                    if (hd[0] is HistoryItemBar bar && IsFinite(bar.Close) && bar.Close > 0)
                        return bar.Close;
                    if (hd[0] is HistoryItemLast tick && IsFinite(tick.Price) && tick.Price > 0)
                        return tick.Price;
                }
            }
            catch { }

            try
            {
                var symbol = ResolveActiveSymbol();
                if (symbol != null)
                {
                    if (IsFinite(symbol.Last) && symbol.Last > 0)
                        return symbol.Last;
                    if (IsFinite(symbol.Bid) && symbol.Bid > 0)
                        return symbol.Bid;
                }
            }
            catch { }

            return double.NaN;
        }

        private static void DrawMtfLevelLine(Graphics graphics, IChartWindowCoordinatesConverter converter, Pen pen, int left, int right, double price)
        {
            var y = (float)converter.GetChartY(price);
            graphics.DrawLine(pen, left, y, right, y);
        }

        private void PaintMtfBiasTape(PaintChartEventArgs args)
        {
            if (!ShowMtf3Ma || !ShowMtfBiasTape || !MtfConfirmation || HistoricalData == null)
                return;

            var window = CurrentChart?.MainWindow;
            if (window == null || !window.IsMainWindow)
                return;

            var graphics = args?.Graphics;
            var converter = window.CoordinatesConverter;
            if (graphics == null || converter == null || CurrentChart == null)
                return;

            var barsWidth = Math.Max(1, CurrentChart.BarsWidth);
            var tapeHeight = Math.Max(2, MtfBiasTapeHeight);
            var top = args.Rectangle.Bottom - tapeHeight;

            var leftIndex = Math.Max(0, args.LeftVisibleBarIndex);
            var rightIndex = Math.Min(HistoricalData.Count - 1, args.RightVisibleBarIndex);
            if (leftIndex > rightIndex)
                return;

            var previousClip = graphics.ClipBounds;
            graphics.SetClip(args.Rectangle);

            using var longBrush = new SolidBrush(MtfBiasTapeLongColor);
            using var shortBrush = new SolidBrush(MtfBiasTapeShortColor);

            for (var i = leftIndex; i <= rightIndex; i++)
            {
                var bias = GetMtfTapeBias(i);
                if (bias == 0)
                    continue;

                if (HistoricalData[i, SeekOriginHistory.Begin] is not HistoryItemBar bar)
                    continue;

                var x = (float)converter.GetChartX(bar.TimeLeft);
                graphics.FillRectangle(bias > 0 ? longBrush : shortBrush, x, top, barsWidth, tapeHeight);
            }

            graphics.SetClip(previousClip);
        }

        /// <summary>
        /// +1 long (MA1 &lt; MA2 &lt; MTF1 &lt; MTF2), -1 short (MA1 &gt; MA2 &gt; MTF1 &gt; MTF2), 0 neutral.
        /// </summary>
        private int GetMtfTapeBias(int barIndexFromBegin)
        {
            var ma1Value = GetValue(barIndexFromBegin, 0, SeekOriginHistory.Begin);
            var ma2Value = GetValue(barIndexFromBegin, 1, SeekOriginHistory.Begin);
            var mtf1Value = GetValue(barIndexFromBegin, 3, SeekOriginHistory.Begin);
            var mtf2Value = GetValue(barIndexFromBegin, 4, SeekOriginHistory.Begin);

            if (!IsFinite(ma1Value) || !IsFinite(ma2Value) || !IsFinite(mtf1Value) || !IsFinite(mtf2Value))
                return 0;

            if (ma1Value > ma2Value && ma2Value > mtf1Value && mtf1Value > mtf2Value)
                return -1;

            if (ma1Value < ma2Value && ma2Value < mtf1Value && mtf1Value < mtf2Value)
                return 1;

            return 0;
        }

        private void InitMtfOverlay()
        {
            if (Symbol == null || HistoricalData == null || HistoricalData.Count == 0)
                return;

            // ToTime = default keeps the HTF series open so new bars keep updating in realtime.
            mtfHistory = Symbol.GetHistory(new HistoryRequestParameters
            {
                Symbol = Symbol,
                FromTime = HistoricalData.FromTime,
                ToTime = default,
                Aggregation = new HistoryAggregationTime(MtfPeriod, Symbol.HistoryType)
            });

            if (mtfHistory == null)
                return;

            mtfEma1 = Core.Instance.Indicators.BuiltIn.EMA(MtfEma1Period, SourcePrice);
            mtfEma2 = Core.Instance.Indicators.BuiltIn.EMA(MtfEma2Period, SourcePrice);

            mtfHistory.AddIndicator(mtfEma1);
            mtfHistory.AddIndicator(mtfEma2);
        }

        private void UpdateMtfValues()
        {
            if (!MtfConfirmation || mtfHistory == null || mtfEma1 == null || mtfEma2 == null)
            {
                SetValue(double.NaN, 3);
                SetValue(double.NaN, 4);
                return;
            }

            if (mtfHistory.Count == 0)
            {
                SetValue(double.NaN, 3);
                SetValue(double.NaN, 4);
                return;
            }

            var index = mtfHistory.GetIndexByTime(Time().Ticks);
            // If the LTF bar is past the last mapped HTF timestamp, keep using the latest HTF bar.
            var offset = index < 0 ? 0 : (int)index;

            var mtf1 = mtfEma1.GetValue(offset);
            var mtf2 = mtfEma2.GetValue(offset);

            if (!IsFinite(mtf1))
                mtf1 = GetValue(1, 3);
            if (!IsFinite(mtf2))
                mtf2 = GetValue(1, 4);

            SetValue(IsFinite(mtf1) ? mtf1 : double.NaN, 3);
            SetValue(IsFinite(mtf2) ? mtf2 : double.NaN, 4);
        }

        private void DisposeCurrentMaIndicators()
        {
            if (ma1 != null)
            {
                RemoveIndicator(ma1);
                ma1 = null;
            }

            if (ma2 != null)
            {
                RemoveIndicator(ma2);
                ma2 = null;
            }

            if (ma3 != null)
            {
                RemoveIndicator(ma3);
                ma3 = null;
            }
        }

        private void DisposeMtfResources()
        {
            if (mtfHistory != null)
            {
                if (mtfEma1 != null)
                    mtfHistory.RemoveIndicator(mtfEma1);

                if (mtfEma2 != null)
                    mtfHistory.RemoveIndicator(mtfEma2);

                mtfHistory.Dispose();
                mtfHistory = null;
            }

            mtfEma1 = null;
            mtfEma2 = null;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private void ApplyMtfLineAppearance()
        {
            SetLineSeriesAppearance(0, Ma1Color, 2, LineStyle.Solid);
            SetLineSeriesAppearance(1, Ma2Color, 2, LineStyle.Solid);
            SetLineSeriesAppearance(2, Ma3Color, 2, LineStyle.Solid);
            SetLineSeriesAppearance(3, MtfEma1Color, MtfEma1Width, MtfEma1Style);
            SetLineSeriesAppearance(4, MtfEma2Color, MtfEma2Width, MtfEma2Style);
        }

        private void SetLineSeriesAppearance(int lineIndex, Color color, int width, LineStyle style)
        {
            if (lineIndex < 0 || lineIndex >= LinesSeries.Length || LinesSeries[lineIndex] == null)
                return;

            LinesSeries[lineIndex].Color = color;
            LinesSeries[lineIndex].Width = width;
            LinesSeries[lineIndex].Style = style;
        }

        private (int minLine, int maxLine) GetMinMaxPeriodLineIndices()
        {
            var periods = new[] { Ma1Period, Ma2Period, Ma3Period };
            var minLine = 0;
            var maxLine = 0;

            for (var i = 1; i < periods.Length; i++)
            {
                if (periods[i] < periods[minLine])
                    minLine = i;

                if (periods[i] > periods[maxLine])
                    maxLine = i;
            }

            return (minLine, maxLine);
        }

        private void UpdateMinMaxCloud(int line1, int line2, bool shouldBeActive)
        {
            var pairChanged = line1 != activeCloudLine1 || line2 != activeCloudLine2;

            if (minMaxCloudActive && (pairChanged || !shouldBeActive))
            {
                EndCloud(activeCloudLine1, activeCloudLine2, Color.Empty);
                minMaxCloudActive = false;
            }

            if (shouldBeActive && (!minMaxCloudActive || pairChanged))
            {
                BeginCloud(line1, line2, CloudColor);
                minMaxCloudActive = true;
                activeCloudLine1 = line1;
                activeCloudLine2 = line2;
            }
            else if (!shouldBeActive)
            {
                activeCloudLine1 = -1;
                activeCloudLine2 = -1;
            }
        }
    }
}
