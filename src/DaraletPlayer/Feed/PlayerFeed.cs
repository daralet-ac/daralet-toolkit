using System;
using System.Collections.Generic;
using System.Linq;
using Decal.Adapter;

namespace DaraletPlayer.Feed {
    public enum FeedStatus {
        /// <summary>Waiting for the server to answer @playerui hello.</summary>
        Connecting,
        Ready,
        /// <summary>The server doesn't have @playerui, so it isn't running daralet-ACE (or is an older build).</summary>
        Unsupported,
    }

    /// <summary>
    /// Asks the server for data with @playerui and reads the replies. The replies come in as system chat, which is read from
    /// the raw 0xF7E0 network message and hidden from the chat window.
    /// </summary>
    public class PlayerFeed : IDisposable {
        public const string KindHello = "hello";

        /// <summary>The server's /bank inscribe and /bank icon take a pack's id ("#8000ABCD").</summary>
        public const string FeaturePackId = "packid";

        /// <summary>The server's describe takes what the vendor you last opened sells.</summary>
        public const string FeatureVendorDescribe = "vendordescribe";

        /// <summary>
        /// The server's describe takes any item the game's appraisal could: one on the ground, one someone else wields or
        /// holds, one in a container you have open. Its descriptions carry the item's own Use text (`use`) too.
        /// </summary>
        public const string FeatureWorldDescribe = "worlddescribe";
        public const string KindFellowship = "fellowship";
        public const string KindTargets = "targets";
        public const string KindPosition = "position";
        public const string KindBank = "bank";
        public const string KindBankWindow = "bankwindow";
        public const string KindLootWindow = "lootwindow";
        public const string KindMarket = "market";
        public const string KindBroker = "broker";
        public const string KindArena = "arena";
        public const string KindCorpse = "corpse";
        public const string KindSalvage = "salvage";
        public const string KindDescribe = "describe";
        public const string KindCharacter = "character";
        public const string KindQuests = "quests";
        public const string KindAbandon = "abandon";
        public const string KindRecipes = "recipes";
        public const string KindRecipeBook = "recipebook";
        public const string KindRollRanges = "rollranges";
        public const string KindLfg = "lfg";
        public const string KindSocial = "social";
        public const string KindFriend = "friend";
        public const string KindSquelch = "squelch";
        public const string KindAllegiance = "allegiance";
        public const string KindFellowCreate = "fellowcreate";
        public const string KindShareItem = "shareitem";
        public const string KindShareAgain = "shareagain";
        public const string KindShared = "shared";
        public const string KindXp = "xp";
        public const string KindStyle = "style";

        // chat types, which Decal passes as the colour
        private const int TellChat = 3;
        private const int SystemChat = 5;
        private const int HelpChat = 15;

        private const uint ServerMessageType = 0xF7E0;
        private const uint GameEventMessageType = 0xF7B0;

        /// <summary>
        /// The server's word that an object is new or changed as a whole: CreateObject (a bought unique sent again) and
        /// UpdateObject (an item changed in place: the salvage refinery makes a bag a tier up under the same id). Either
        /// way, what the server last described of it is out of date.
        /// </summary>
        private const uint CreateObjectMessageType = 0xF745;
        private const uint UpdateObjectMessageType = 0xF7DB;
        private const int UpdateHealthEvent = 0x01C0;

        /// <summary>A request with no reply after this long is sent again.</summary>
        private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(3);

        /// <summary>The server ignores a request sooner than 400ms after the last of its kind, so never closer than this.</summary>
        private static readonly TimeSpan MinInterval = TimeSpan.FromMilliseconds(500);

        /// <summary>How long after asking for a Recipe Book it's asked for again, while it hasn't come.</summary>
        private static readonly TimeSpan RecipeBookRetry = TimeSpan.FromSeconds(10);

        /// <summary>Chat this soon after a command the plugin sent is kept as that command's reply.</summary>
        private static readonly TimeSpan CommandReplyWindow = TimeSpan.FromSeconds(3);

        private readonly ReplyAssembler assembler = new ReplyAssembler();
        private readonly Dictionary<string, DateTime> waitingSince = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, DateTime> lastSentAt = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, string> lastSentArguments = new Dictionary<string, string>();
        /// <summary>Kinds to ask for again at the next Refresh the server allows, whatever its interval.</summary>
        private readonly HashSet<string> soon = new HashSet<string>();
        private readonly Dictionary<uint, TargetInfo> targets = new Dictionary<uint, TargetInfo>();
        private readonly Dictionary<uint, float> clientHealth = new Dictionary<uint, float>();

        /// <summary>Whether the server last said it leaves the game's window out (bankwindow, lootwindow), by kind.</summary>
        private readonly Dictionary<string, bool> windowSettings = new Dictionary<string, bool>();

        private readonly DescribeRequests describes = new DescribeRequests(RequestTimeout);
        private readonly SharedItemRequests shared = new SharedItemRequests(RequestTimeout);

        private DateTime lastCommandSentAt = DateTime.MinValue;
        private bool disposed;

        /// <summary>Polling waits till then after the server said you aren't in the world (NotInWorld).</summary>
        private DateTime pausedUntil = DateTime.MinValue;

        /// <summary>The not-in-world refusal is logged once a session, not every few seconds.</summary>
        private bool notInWorldLogged;

        /// <summary>A look picked in an item's Style menu, sent once the server allows (SendStyleChoice).</summary>
        private string pendingStyle;

        /// <summary>A stray piece of a reply is logged once, not every second.</summary>
        private bool pieceLogged;

        public PlayerFeed() {
            CoreManager.Current.EchoFilter.ServerDispatch += EchoFilter_ServerDispatch;
            CoreManager.Current.ChatBoxMessage += Core_ChatBoxMessage;
            CoreManager.Current.RenderFrame += Core_RenderFrame;
        }

        public FeedStatus Status { get; private set; } = FeedStatus.Connecting;
        public HelloInfo Hello { get; private set; }

        /// <summary>Your fellowship, or null when you aren't in one (or before the first reply).</summary>
        public FellowshipInfo Fellowship { get; private set; }
        public DateTime FellowshipUpdatedAt { get; private set; } = DateTime.MinValue;

        /// <summary>
        /// Whether fellowship requests ask for each fellow's buffs and debuffs too (the fellowship window shows them). Every
        /// tab asking for the fellowship asks the same way, through RefreshFellowship, or each would count as new arguments
        /// and the requests would never wait their interval.
        /// </summary>
        public Func<bool> WantFellowSpells { get; set; } = () => false;

        /// <summary>Your friends, squelches, allegiance and social options, or null before the first reply.</summary>
        public SocialInfo Social { get; private set; }
        public DateTime SocialUpdatedAt { get; private set; } = DateTime.MinValue;

        /// <summary>When the last targets reply came. Spell timers count down from it.</summary>
        public DateTime TargetsUpdatedAt { get; private set; } = DateTime.MinValue;

        /// <summary>Where the server last said you are (asked for indoors only), or null before the first reply.</summary>
        public PositionInfo Position { get; private set; }

        /// <summary>Your bank, or null before the first reply.</summary>
        public BankInfo Bank { get; private set; }

        /// <summary>Your side of the market, or null before the first reply.</summary>
        public MarketInfo Market { get; private set; }
        public DateTime MarketUpdatedAt { get; private set; } = DateTime.MinValue;

        /// <summary>The arena as you see it, or null before the first reply.</summary>
        public ArenaInfo Arena { get; private set; }
        public DateTime ArenaUpdatedAt { get; private set; } = DateTime.MinValue;

        /// <summary>Your character stats, the Combat Focus appraisal's, or null before the first reply.</summary>
        public CharacterInfo Character { get; private set; }
        public DateTime CharacterUpdatedAt { get; private set; } = DateTime.MinValue;

        /// <summary>Your level's XP and your rested experience, for the XP bar, or null before the first reply.</summary>
        public XpInfo Xp { get; private set; }
        public DateTime XpUpdatedAt { get; private set; } = DateTime.MinValue;

        /// <summary>The ranges loot rolls each filter stat in, the same for everyone, or null before the first reply.</summary>
        public RollRangesInfo RollRanges { get; private set; }

        /// <summary>Your contracts, as the Quests tab shows them, or null before the first reply.</summary>
        public QuestsInfo Quests { get; private set; }
        public DateTime QuestsUpdatedAt { get; private set; } = DateTime.MinValue;

        /// <summary>Your trade skills and the found recipes you know, or null before the first reply.</summary>
        public RecipesInfo Recipes { get; private set; }

        /// <summary>The Recipe Books the server has sent, by trade skill.</summary>
        private readonly Dictionary<int, RecipeBookInfo> recipeBooks = new Dictionary<int, RecipeBookInfo>();

        /// <summary>Looking for group, as the Find a group tab shows it, or null before the first reply.</summary>
        public LfgInfo Lfg { get; private set; }
        public DateTime LfgUpdatedAt { get; private set; } = DateTime.MinValue;

        /// <summary>The last corpse the server described, or null.</summary>
        public CorpseInfo Corpse { get; private set; }
        public DateTime CorpseUpdatedAt { get; private set; } = DateTime.MinValue;

        /// <summary>Carried items the server has described (@playerui describe), by guid, for the tooltips.</summary>
        public Dictionary<uint, CorpseItemInfo> Described { get; } = new Dictionary<uint, CorpseItemInfo>();
        public DateTime DescribedUpdatedAt { get; private set; } = DateTime.MinValue;

        /// <summary>
        /// An answer to ShareItem: the item linked (its code for the chat line), or why it couldn't be. Raised on the game's
        /// thread, as every reply is read.
        /// </summary>
        public event Action<ShareReplyInfo> ItemShared;

        /// <summary>What the server last said about each item's looks (@playerui style), by guid, for the Style menus.</summary>
        public Dictionary<uint, ItemStylesInfo> ItemStyles { get; } = new Dictionary<uint, ItemStylesInfo>();

        /// <summary>
        /// When the latest bank request had been sent by the time a bank reply came: a reply to one sent after a command
        /// has what the command changed.
        /// </summary>
        public DateTime BankAskedAt { get; private set; } = DateTime.MinValue;

        /// <summary>The last command a tab sent with SendCommand, and the chat that came back for it.</summary>
        public string LastCommand { get; private set; }
        public List<string> LastCommandReply { get; } = new List<string>();

        /// <summary>Whether the server answers this request. False before hello comes back.</summary>
        public bool Supports(string kind) {
            return Hello?.Kinds != null && Array.IndexOf(Hello.Kinds, kind) >= 0;
        }

        /// <summary>Whether the server's commands take this (HelloInfo.Features). False before hello comes back.</summary>
        public bool HasFeature(string feature) {
            return Hello?.Features != null && Array.IndexOf(Hello.Features, feature) >= 0;
        }

        public bool IsWaitingFor(string kind) {
            return waitingSince.TryGetValue(kind, out var since) && DateTime.UtcNow - since < RequestTimeout;
        }

        /// <summary>Sends @playerui with a request, unless the same request is already waiting on a reply.</summary>
        public void Request(string kind, string arguments = null) {
            // a copy of the plugin that's been shut down (the loader swapping in a new build) must not keep asking: its chat
            // filter is gone, so the replies would land in the chat window
            if (disposed) {
                return;
            }

            if (Status != FeedStatus.Ready && kind != KindHello) {
                return;
            }

            if (IsWaitingFor(kind)) {
                return;
            }

            // out of the world (a teleport, or stuck after one): every request would only bring back a refusal
            if (DateTime.UtcNow < pausedUntil) {
                return;
            }

            waitingSince[kind] = DateTime.UtcNow;
            lastSentAt[kind] = DateTime.UtcNow;
            lastSentArguments[kind] = arguments ?? "";

            var command = string.IsNullOrEmpty(arguments) ? "@playerui " + kind : $"@playerui {kind} {arguments}";
            CoreManager.Current.Actions.InvokeChatParser(command);
        }

        /// <summary>
        /// Called every frame by whatever shows the data: asks again once the last request is older than interval, or as
        /// soon as the server allows when the arguments changed (a new target shows at once).
        /// </summary>
        public void Refresh(string kind, TimeSpan interval, string arguments = null) {
            if (!Supports(kind)) {
                return;
            }

            var sentAt = lastSentAt.TryGetValue(kind, out var at) ? at : DateTime.MinValue;
            var sinceSent = DateTime.UtcNow - sentAt;
            var changed = !lastSentArguments.TryGetValue(kind, out var sent) || sent != (arguments ?? "");

            if (sinceSent < MinInterval) {
                return;
            }

            if (changed) {
                // a reply to the old arguments may still come, but asking now means the new ones aren't held up by it
                waitingSince.Remove(kind);
            }

            if (changed || sinceSent > interval || soon.Contains(kind)) {
                soon.Remove(kind);
                Request(kind, arguments);
            }
        }

        /// <summary>Refresh for the fellowship, asking for the fellows' spells when the fellowship window shows them.</summary>
        public void RefreshFellowship(TimeSpan interval) {
            Refresh(KindFellowship, interval, WantFellowSpells() ? "spells" : null);
        }

        /// <summary>
        /// Asks for the social reply again as soon as the server allows: after a button changes your friends, squelches or
        /// allegiance, so the list shows it without waiting for the next refresh.
        /// </summary>
        public void RefreshSocialSoon() {
            lastSentAt.Remove(KindSocial);
            waitingSince.Remove(KindSocial);
        }

        /// <summary>
        /// Asks for the bank reply again as soon as the server allows: after a pack's tags change, so the Tags list and
        /// the pack's name show what the server now has.
        /// </summary>
        public void RefreshBankSoon() {
            // not sooner than MinInterval after the last, which the server would drop; whoever calls RefreshBank asks
            waitingSince.Remove(KindBank);
            soon.Add(KindBank);
        }

        /// <summary>
        /// Refresh for the bank, with the arguments it was last asked with (InventoryTab's open container), so a caller
        /// that only wants the carried packs' tags doesn't count as new arguments each frame.
        /// </summary>
        public void RefreshBank(TimeSpan interval) {
            Refresh(KindBank, interval, lastSentArguments.TryGetValue(KindBank, out var arguments) ? arguments : null);
        }

        /// <summary>
        /// Tells the server whether to leave the game's window out for the plugin's (bankwindow, lootwindow). The server
        /// forgets at logout, so this is called every frame, and sends only while the server's last word differs.
        /// </summary>
        public void WantWindow(string kind, bool wanted) {
            if (Status != FeedStatus.Ready || !Supports(kind) || IsWaitingFor(kind)) {
                return;
            }

            if (!windowSettings.TryGetValue(kind, out var current) || current != wanted) {
                Request(kind, wanted ? "on" : "off");
            }
        }

        /// <summary>
        /// Sends a player command (/bank sort, say) and keeps the chat that comes back in the next few seconds as its reply.
        /// The chat still shows in the chat window too.
        /// </summary>
        public void SendCommand(string command) {
            if (disposed) {
                return;
            }

            LastCommand = command;
            LastCommandReply.Clear();
            lastCommandSentAt = DateTime.UtcNow;
            CoreManager.Current.Actions.InvokeChatParser(command);
        }

        /// <summary>
        /// Asks the server to describe one of your items, unless it has; requests go out 20 items at a time. The answer
        /// lands in Described. Safe to call every frame: one not answered is asked about again only now and then
        /// (DescribeRequests).
        /// </summary>
        public void Describe(uint guid) {
            if (guid != 0 && !Described.ContainsKey(guid)) {
                describes.Ask(guid, DateTime.UtcNow);
            }
        }

        /// <summary>
        /// Asks the server to describe an item afresh, showing what it said before until the answer comes: some changes
        /// (a treatment wearing off) aren't sent to the client at all.
        /// </summary>
        public void DescribeAgain(uint guid) {
            describes.Ask(guid, DateTime.UtcNow);
        }

        /// <summary>
        /// Asks the server to keep one of your items for a link in chat (@playerui shareitem); the answer comes as ItemShared.
        /// False when the server can't, or one is still on its way.
        /// </summary>
        public bool ShareItem(uint guid) {
            if (disposed || guid == 0 || Status != FeedStatus.Ready || !Supports(KindShareItem) || IsWaitingFor(KindShareItem)) {
                return false;
            }

            if (lastSentAt.TryGetValue(KindShareItem, out var at) && DateTime.UtcNow - at < MinInterval) {
                return false;
            }

            Request(KindShareItem, Display.TargetArguments(new[] { guid }));
            return true;
        }

        /// <summary>
        /// Asks the server which looks one of your items has (@playerui style); the answer lands in ItemStyles. Each time
        /// a Style menu opens, since a quest can unlock a look.
        /// </summary>
        public void AskStyles(uint guid) {
            if (guid != 0 && Supports(KindStyle)) {
                waitingSince.Remove(KindStyle);
                Request(KindStyle, Display.TargetArguments(guid));
            }
        }

        /// <summary>
        /// Switches one of your items to a look, by its number in ItemStyles (from 1), as /style does; the server says in
        /// chat what happened and answers with the looks again. Sent on the next frame the server allows.
        /// </summary>
        public void ChooseStyle(uint guid, int number) {
            if (guid != 0 && number > 0 && Supports(KindStyle)) {
                pendingStyle = $"{Display.TargetArguments(guid)} {number}";
            }
        }

        private void SendStyleChoice() {
            if (pendingStyle == null || disposed || Status != FeedStatus.Ready) {
                return;
            }

            // the menu's own request may have gone out a moment ago: the server drops one sooner than 400ms after it
            if (lastSentAt.TryGetValue(KindStyle, out var at) && DateTime.UtcNow - at < MinInterval) {
                return;
            }

            waitingSince.Remove(KindStyle);
            Request(KindStyle, pendingStyle);
            pendingStyle = null;
        }

        /// <summary>
        /// Asks the server to keep someone else's chat link under your name too, to pass on (@playerui shareagain); the answer
        /// comes as ItemShared. False when the server can't, or one is still on its way.
        /// </summary>
        public bool ShareAgain(string key) {
            if (disposed || string.IsNullOrEmpty(key) || Status != FeedStatus.Ready || !Supports(KindShareAgain)
                || IsWaitingFor(KindShareAgain)) {
                return false;
            }

            if (lastSentAt.TryGetValue(KindShareAgain, out var at) && DateTime.UtcNow - at < MinInterval) {
                return false;
            }

            Request(KindShareAgain, key);
            return true;
        }

        /// <summary>
        /// The item a chat link names, asking the server for it the first time (@playerui shared, up to 10 keys a request);
        /// null until it's come, and for text in brackets that isn't a link. Safe to call every frame.
        /// </summary>
        public SharedItemInfo SharedItem(string key) {
            var item = shared.Find(key);

            if (item == null && Supports(KindShared)) {
                shared.Ask(key, DateTime.UtcNow);
            }

            return item;
        }

        /// <summary>
        /// A new line names this link: asks again, as the speaker may have linked another item by that name since.
        /// </summary>
        public void RefreshSharedItem(string key) {
            shared.Forget(key);

            if (Supports(KindShared)) {
                shared.Ask(key, DateTime.UtcNow);
            }
        }

        /// <summary>
        /// A trade skill's Recipe Book, or null until it comes. Asked for once, and again when the server's recipes have
        /// changed (RecipesInfo.Version), the old one showing meanwhile. Safe to call every frame.
        /// </summary>
        public RecipeBookInfo RecipeBook(int skill) {
            recipeBooks.TryGetValue(skill, out var book);

            if (skill != 0 && (book == null || Recipes != null && book.Version != Recipes.Version)) {
                Refresh(KindRecipeBook, RecipeBookRetry, skill.ToString());
            }

            return book;
        }

        /// <summary>Asks for your skills and learned recipes at once: a found recipe has just been used.</summary>
        public void RefreshRecipesSoon() {
            soon.Add(KindRecipes);
        }

        /// <summary>Where the description of an item not yet described stands.</summary>
        public DescribeState DescribeStateOf(uint guid) {
            return Described.ContainsKey(guid) ? DescribeState.None : describes.State(guid);
        }

        /// <summary>What to show in place of an item's details while there's no description of it.</summary>
        public string DescribeWaitText(uint guid) {
            switch (DescribeStateOf(guid)) {
                case DescribeState.NotYours:
                    return "No details: the server only describes what you carry or wear, and the bank's items while "
                        + "it's open.";
                case DescribeState.NoAnswer:
                    return "The server didn't answer (it may be busy). Asking again shortly...";
                default:
                    return "Getting the details...";
            }
        }

        /// <summary>
        /// Forgets what the server described of the object a CreateObject or UpdateObject is about (its id straight after the
        /// message type), so it's asked for again the next time something wants it: a description was kept until the plugin
        /// restarted, and a bag the salvage refinery had made Wk10 (3) still showed as the W9 (6) it was.
        /// </summary>
        private void ForgetDescription(byte[] message) {
            if (message == null || message.Length < 8) {
                return;
            }

            var guid = BitConverter.ToUInt32(message, 4);

            if (Described.Remove(guid)) {
                describes.Forget(guid);
                PluginCore.LogFile($"[describe] 0x{guid:X8} was sent again or changed: described afresh when next wanted");
            }
        }

        /// <summary>Forgets every description, so they're asked for again (an item's stats can change: tinkering, say).</summary>
        public void ClearDescriptions() {
            Described.Clear();
            describes.Clear();
        }

        /// <summary>What the server last said about a creature, or null if it hasn't been asked about yet.</summary>
        public TargetInfo Target(uint guid) {
            return targets.TryGetValue(guid, out var target) ? target : null;
        }

        /// <summary>The health the client was last told for an object (0 to 1), as its own health bar shows it, or null.</summary>
        public float? ClientHealth(uint guid) {
            return clientHealth.TryGetValue(guid, out var health) ? health : (float?)null;
        }

        public void Dispose() {
            disposed = true;
            CoreManager.Current.EchoFilter.ServerDispatch -= EchoFilter_ServerDispatch;
            CoreManager.Current.ChatBoxMessage -= Core_ChatBoxMessage;
            CoreManager.Current.RenderFrame -= Core_RenderFrame;
        }

        private void SendDescribeBatch() {
            if (disposed || Status != FeedStatus.Ready || !Supports(KindDescribe)) {
                return;
            }

            var now = DateTime.UtcNow;

            if (now - describes.SentAt < MinInterval) {
                return;
            }

            var batch = describes.Next(now);

            if (batch == null) {
                return;
            }

            // DescribeRequests decides when one has waited long enough, so a reply never came to the last
            waitingSince.Remove(KindDescribe);
            Request(KindDescribe, Display.TargetArguments(batch));
        }

        private void SendSharedBatch() {
            if (disposed || Status != FeedStatus.Ready || !Supports(KindShared)) {
                return;
            }

            var now = DateTime.UtcNow;

            if (now - shared.SentAt < MinInterval) {
                return;
            }

            var batch = shared.Next(now);

            if (batch == null) {
                return;
            }

            // SharedItemRequests decides when one has waited long enough
            waitingSince.Remove(KindShared);
            PluginCore.LogFile($"[item-link] asked: {string.Join(" ", batch)}");
            Request(KindShared, string.Join(" ", batch));
        }

        private void Core_RenderFrame(object sender, EventArgs e) {
            try {
                // LoginStatus 3 is fully logged in
                if (Status == FeedStatus.Connecting && CoreManager.Current.CharacterFilter.LoginStatus == 3) {
                    Request(KindHello);
                }

                SendDescribeBatch();
                SendSharedBatch();
                SendStyleChoice();
            }
            catch (Exception ex) {
                PluginCore.Log(ex);
            }
        }

        private void EchoFilter_ServerDispatch(object sender, NetworkMessageEventArgs e) {
            try {
                if (e.Message.Type == UpdateObjectMessageType || e.Message.Type == CreateObjectMessageType) {
                    ForgetDescription(e.Message.RawData);
                    return;
                }

                if (e.Message.Type == GameEventMessageType) {
                    if (e.Message.Value<int>("event") == UpdateHealthEvent) {
                        NoteClientHealth(e.Message);
                    }

                    return;
                }

                if (e.Message.Type != ServerMessageType) {
                    return;
                }

                if (assembler.TryAdd(e.Message.Value<string>("text"), out var kind, out var json)) {
                    HandleReply(kind, json);
                }
            }
            catch (Exception ex) {
                PluginCore.Log(ex);
            }
        }

        /// <summary>The health the client asks for when something is selected: all a player target gets.</summary>
        private void NoteClientHealth(Message message) {
            // only the current targets matter, so don't let it grow over a long session
            if (clientHealth.Count > 256) {
                clientHealth.Clear();
            }

            clientHealth[unchecked((uint)message.Value<int>("object"))] = message.Value<float>("health");
        }

        private void Core_ChatBoxMessage(object sender, ChatTextInterceptEventArgs e) {
            try {
                var text = e.Text ?? "";

                if (ReplyAssembler.IsReplyChat(text)) {
                    e.Eat = true;
                    return;
                }

                if (ReplyAssembler.LooksLikeReplyPiece(text)) {
                    e.Eat = true;

                    if (!pieceLogged) {
                        pieceLogged = true;
                        var start = text.Length > 200 ? text.Substring(0, 200) : text;
                        PluginCore.LogFile("A piece of a server reply to the plugin reached chat on its own line (hidden): " + start);
                    }

                    return;
                }

                if (text.StartsWith("Unknown command: playerui", StringComparison.OrdinalIgnoreCase)) {
                    Status = FeedStatus.Unsupported;
                    waitingSince.Clear();
                    e.Eat = true;
                    return;
                }

                if (NotInWorld.IsRefusal(text)) {
                    pausedUntil = DateTime.UtcNow + NotInWorld.Pause;
                    waitingSince.Clear();

                    if (!notInWorldLogged) {
                        notInWorldLogged = true;
                        PluginCore.LogFile("[feed] The server said we aren't in the world; polling paused: " + text.Trim());
                    }

                    // a button the player pressed (SendCommand) should say why nothing happened; polling's never should
                    var pressed = LastCommand?.StartsWith("@playerui", StringComparison.Ordinal) == true
                        && DateTime.UtcNow - lastCommandSentAt < CommandReplyWindow;

                    if (!pressed) {
                        e.Eat = true;
                        return;
                    }
                }

                // only the server's System and Help lines (not someone talking nearby), and the Market Broker's tells
                var brokerTell = e.Color == TellChat && text.StartsWith("Market Broker tells you", StringComparison.Ordinal);
                var fromServer = e.Color == SystemChat || e.Color == HelpChat || brokerTell;

                if (fromServer && DateTime.UtcNow - lastCommandSentAt < CommandReplyWindow && text.Trim().Length > 0) {
                    LastCommandReply.Add(text.TrimEnd('\r', '\n'));
                }
            }
            catch (Exception ex) {
                PluginCore.Log(ex);
            }
        }

        private void HandleReply(string kind, string json) {
            waitingSince.Remove(kind);

            switch (kind) {
                case KindHello:
                    Hello = Json.Read<HelloInfo>(json);
                    Status = FeedStatus.Ready;
                    break;
                case KindFellowship:
                    Fellowship = Json.Read<FellowshipInfo>(json);
                    FellowshipUpdatedAt = DateTime.UtcNow;
                    break;
                case KindCorpse:
                    Corpse = Json.Read<CorpseInfo>(json);
                    CorpseUpdatedAt = DateTime.UtcNow;
                    break;
                case KindDescribe: {
                    var items = Json.Read<List<CorpseItemInfo>>(json) ?? new List<CorpseItemInfo>();

                    foreach (var item in items) {
                        Described[item.Guid] = item;
                    }

                    describes.Answered(items.Select(i => i.Guid), DateTime.UtcNow);
                    DescribedUpdatedAt = DateTime.UtcNow;
                    break;
                }
                case KindShareItem:
                case KindShareAgain:
                    ItemShared?.Invoke(Json.Read<ShareReplyInfo>(json));
                    break;
                case KindStyle: {
                    var styles = Json.Read<ItemStylesInfo>(json);

                    if (styles != null && styles.Guid != 0) {
                        ItemStyles[styles.Guid] = styles;
                    }

                    break;
                }
                case KindShared: {
                    var lookup = Json.Read<SharedLookupInfo>(json);
                    var found = lookup?.Items?.Select(i => i.Key) ?? Enumerable.Empty<string>();
                    var none = lookup?.Missing ?? new List<string>();
                    PluginCore.LogFile($"[item-link] answer: found [{string.Join(" ", found)}], none [{string.Join(" ", none)}]");
                    shared.Answered(lookup, DateTime.UtcNow);
                    break;
                }
                case KindArena:
                    Arena = Json.Read<ArenaInfo>(json);
                    ArenaUpdatedAt = DateTime.UtcNow;
                    break;
                case KindCharacter:
                    Character = Json.Read<CharacterInfo>(json);
                    CharacterUpdatedAt = DateTime.UtcNow;
                    break;
                case KindXp:
                    Xp = Json.Read<XpInfo>(json);
                    XpUpdatedAt = DateTime.UtcNow;
                    break;
                case KindRollRanges:
                    RollRanges = Json.Read<RollRangesInfo>(json);
                    break;
                case KindQuests:
                    Quests = Json.Read<QuestsInfo>(json);
                    QuestsUpdatedAt = DateTime.UtcNow;
                    break;
                case KindRecipes:
                    Recipes = Json.Read<RecipesInfo>(json);
                    break;
                case KindRecipeBook: {
                    var book = PackedReplyInfo.Read<RecipeBookInfo>(json);
                    recipeBooks[book.Skill] = book;
                    break;
                }
                case KindLfg:
                    Lfg = Json.Read<LfgInfo>(json);
                    LfgUpdatedAt = DateTime.UtcNow;
                    break;
                case KindSocial:
                    Social = Json.Read<SocialInfo>(json);
                    SocialUpdatedAt = DateTime.UtcNow;
                    break;
                case KindMarket:
                    Market = Json.Read<MarketInfo>(json);
                    MarketUpdatedAt = DateTime.UtcNow;
                    break;
                case KindBank:
                    // also sent unasked when the bank opens or closes, with the plugin's bank window on
                    Bank = Json.Read<BankInfo>(json);
                    BankAskedAt = lastSentAt.TryGetValue(KindBank, out var askedAt) ? askedAt : DateTime.MinValue;
                    break;
                case KindBankWindow:
                case KindLootWindow:
                    windowSettings[kind] = Json.Read<WindowSettingInfo>(json)?.On ?? false;
                    break;
                case KindPosition:
                    Position = Json.Read<PositionInfo>(json);
                    break;
                case KindTargets:
                    // each reply has every creature being watched, so ones that aren't any more drop out here
                    targets.Clear();

                    foreach (var target in Json.Read<List<TargetInfo>>(json) ?? new List<TargetInfo>()) {
                        targets[target.Guid] = target;
                    }

                    TargetsUpdatedAt = DateTime.UtcNow;
                    break;
            }
        }
    }
}
