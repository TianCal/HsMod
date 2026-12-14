using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static HsMod.PluginConfig;

namespace HsMod
{
    public partial class Utils
    {
        // 读取 tools/used_cards.py 生成的 HsUsedCards.json，找出“没用”的卡里可以分解的卡
        public static class UsedCards
        {
            public const string FileName = "HsUsedCards.json";

            public class UsedCardEntry
            {
                public string name;
                public Dictionary<string, int> games = new Dictionary<string, int>();
                public Dictionary<string, Dictionary<string, int>> decks = new Dictionary<string, Dictionary<string, int>>();   // 赛季 -> 卡组类型 -> 对局数
                public string firstSeen;
                public string lastSeen;
            }

            // 只读需要的字段。不能用 Dictionary<string, object>：嵌套的 formats 对象会被反序列化成 JObject，
            // 而游戏自带的裁剪版 Newtonsoft.Json 里 JObject 加载不了（VTable setup failed）。没声明的字段直接跳过
            public class UsedCardsRun
            {
                public string date;
            }

            public class UsedCardsFile
            {
                public List<UsedCardsRun> runs = new List<UsedCardsRun>();
                public Dictionary<string, UsedCardEntry> cards = new Dictionary<string, UsedCardEntry>();
            }

            // 页面上的一行：某张卡的某个版本（普通、金卡、异画或钻石）
            public struct Candidate
            {
                public string CardId;
                public int DbfId;
                public string Name;
                public TAG_PREMIUM Premium;
                public int Owned;          // 这个版本拥有的张数
                public int Count;          // 这个版本要分解的张数
                public int NormalCount;
                public int GoldenCount;
                public int SignatureCount;
                public int DiamondCount;
                public int SellValue;      // 单张分解价
                public bool Used;          // 达到最少对局数
                public int Keep;           // 这张卡（各版本合计）保留几张
                public string KeptText;    // 保留的是哪几张，如“金卡 2”
                public TAG_RARITY Rarity;
                public TAG_CARD_SET Set;
                public TAG_CARDTYPE CardType;
                public int Cost;
                public string Stats;       // 随从“攻/血”、武器“攻/耐久”、地标“耐久”，其他为空
                public string Text;        // 卡牌描述（含 <b>/<i> 等标记，网页显示前再清理）
                public int MaxGames;       // 单个模式单个赛季里的最高对局数，0 表示从没出现过
                public string GamesKey;    // 最高对局数对应的“模式:赛季”
                public List<KeyValuePair<string, int>> Decks;   // 那个赛季里用到这张卡最多的卡组类型
            }

            private static readonly object cacheLock = new object();
            private static UsedCardsFile cachedFile = null;
            private static DateTime cachedFileTime = DateTime.MinValue;

            public static string FilePath => Path.Combine(BepInEx.Paths.ConfigPath, FileName);

            // 网页请求各自在线程池里跑，缓存需要加锁
            public static UsedCardsFile Load()
            {
                if (!File.Exists(FilePath)) return null;
                lock (cacheLock)
                {
                    DateTime time = File.GetLastWriteTimeUtc(FilePath);
                    if (cachedFile == null || time != cachedFileTime)
                    {
                        UsedCardsFile file = JsonConvert.DeserializeObject<UsedCardsFile>(File.ReadAllText(FilePath));
                        if (file?.cards == null)
                            throw new InvalidDataException($"{FilePath} 是空的或格式不对，请重新运行 tools/used_cards.py。");
                        cachedFile = file;
                        cachedFileTime = time;
                    }
                    return cachedFile;
                }
            }

            private static string GetStats(EntityDef def)
            {
                if (def == null) return "";
                if (def.IsMinion() || def.IsWeapon()) return $"{def.GetATK()}/{def.GetHealth()}";   // 武器耐久度现在存在 HEALTH 里
                if (def.IsLocation()) return def.GetHealth().ToString();
                if (def.IsHero() && def.GetArmor() > 0) return $"护甲 {def.GetArmor()}";
                return "";
            }

            // 网页线程里只读卡牌数据库的原始描述：GetCardTextInHand 会经过各种 CardTextBuilder，可能用到只能在主线程访问的游戏状态。
            // 原始描述里 $3（法术伤害）、#3（治疗）只是在数字前加了标记，去掉标记即可
            private static string GetText(EntityDef def)
            {
                try
                {
                    if (def == null) return "";
                    string text = CardTextBuilder.GetRawCardTextInHand(def.GetCardId()) ?? "";
                    // “@”分隔的是条件触发后的替代文字，只显示第一段
                    int at = text.IndexOf('@');
                    if (at >= 0) text = text.Substring(0, at);
                    // 和游戏一样：$/# 后可带 a（攻击力加成）或 d（护甲加成），后面跟数字；其余单独的 $/# 丢掉
                    text = System.Text.RegularExpressions.Regex.Replace(text, @"[$#][ad]?(\d+)", "$1");
                    text = text.Replace("$", "").Replace("#", "");
                    // |4(单数,复数) 取复数形式；{0} 之类由对局数据填的占位符显示为 X
                    text = System.Text.RegularExpressions.Regex.Replace(text, @"\|4\(([^,()]*),([^()]*)\)", "$2");
                    return System.Text.RegularExpressions.Regex.Replace(text, @"\{\d+\}", "X");
                }
                catch (Exception ex)
                {
                    MyLogger(BepInEx.Logging.LogLevel.Warning, $"UsedCards: card text for {def?.GetCardId()}: {ex.Message}");
                    return "";
                }
            }

            // 只要某个模式的某个赛季中达到最少对局数，就算“有用”；名单里没有的卡从没出现过，最高对局数为 0
            private static int GetMaxGames(UsedCardEntry entry, out string key)
            {
                key = null;
                int max = 0;
                if (entry?.games == null) return 0;
                foreach (var season in entry.games)
                {
                    if (key == null || season.Value > max)
                    {
                        max = season.Value;
                        key = season.Key;
                    }
                }
                return max;
            }

            public static bool IsUsed(UsedCardEntry entry, int minGames)
            {
                return entry?.games != null && entry.games.Count > 0 && GetMaxGames(entry, out _) >= minGames;
            }

            // 列出没用的卡里可以分解的行：
            //   “金卡”范围：同时有普通版和金卡的卡，只列金卡（普通版保留）
            //   “全部”范围：拥有的普通版和金卡各占一行，只要有一张就列出
            public static readonly TAG_PREMIUM[] Premiums = { TAG_PREMIUM.NORMAL, TAG_PREMIUM.GOLDEN, TAG_PREMIUM.SIGNATURE, TAG_PREMIUM.DIAMOND };

            public static string PremiumName(TAG_PREMIUM premium)
            {
                switch (premium)
                {
                    case TAG_PREMIUM.GOLDEN: return "金卡";
                    case TAG_PREMIUM.SIGNATURE: return "异画";
                    case TAG_PREMIUM.DIAMOND: return "钻石";
                    default: return "普通";
                }
            }

            // 先保留选中的版本，其余按 钻石 > 异画 > 金卡 > 普通
            private static List<TAG_PREMIUM> KeepOrder(TAG_PREMIUM keepFirst)
            {
                var order = new List<TAG_PREMIUM> { keepFirst };
                foreach (var premium in new[] { TAG_PREMIUM.DIAMOND, TAG_PREMIUM.SIGNATURE, TAG_PREMIUM.GOLDEN, TAG_PREMIUM.NORMAL })
                    if (premium != keepFirst) order.Add(premium);
                return order;
            }

            // 两种范围：
            //   多余张数：每张卡（各版本合计）按卡组上限保留（传说 1 张，其他 2 张），其余可分解；
            //            保留时先算分解不了的版本，再按“优先保留”的顺序。
            //            最少对局数大于 0 时只列不到最少对局数的卡，常用卡的多余张数先留着；为 0 时不按对局数筛选
            //   用得很少：不到最少对局数的卡，每个版本全部分解
            // onlyCardId 不为空时只算这一张卡（分解前按当前收藏重新核对用）
            public static List<Candidate> GetCandidates(UsedCardsFile file, DisenchantSettings.Values settings, string onlyCardId = null)
            {
                var result = new List<Candidate>();
                bool extra = settings.scope != DisenchantSettings.ScopeAll;
                TAG_PREMIUM keepFirst;
                if (!Enum.TryParse(settings.keepFirst, out keepFirst) || !Premiums.Contains(keepFirst)) keepFirst = TAG_PREMIUM.GOLDEN;
                var keepOrder = KeepOrder(keepFirst);
                CollectionManager collectionManager = CollectionManager.Get();

                // 收藏里每个版本是一条记录，按卡牌 ID 合并
                var cards = new Dictionary<string, Dictionary<TAG_PREMIUM, CollectibleCard>>();
                foreach (var record in collectionManager.GetOwnedCards())
                {
                    if (record == null || record.OwnedCount <= 0 || !Premiums.Contains(record.PremiumType)) continue;
                    if (onlyCardId != null && record.CardId != onlyCardId) continue;
                    if (!cards.TryGetValue(record.CardId, out var versions))
                        cards[record.CardId] = versions = new Dictionary<TAG_PREMIUM, CollectibleCard>();
                    versions[record.PremiumType] = record;
                }

                foreach (var card in cards)
                {
                    string cardId = card.Key;
                    CollectibleCard first = card.Value.Values.First();
                    if (first.IsHeroSkin || first.IsMercenaryAbility) continue;
                    // 游戏自己把经典模式（VAN_）的卡视为不可分解
                    if (GameUtils.IsClassicCard(cardId)) continue;
                    int dbfId = GameUtils.TranslateCardIdToDbId(cardId);
                    file.cards.TryGetValue(dbfId.ToString(), out UsedCardEntry entry);
                    bool used = IsUsed(entry, settings.minGames);
                    if (used && (!extra || settings.minGames > 0)) continue;

                    var owned = new Dictionary<TAG_PREMIUM, int>();
                    var sell = new Dictionary<TAG_PREMIUM, int>();
                    foreach (var premium in Premiums)
                    {
                        owned[premium] = collectionManager.GetOwnedCount(cardId, premium);
                        // 不要在网页线程里调用 CraftingManager.Get()：对象不存在时会在当前线程创建、加载资源，导致游戏崩溃
                        sell[premium] = card.Value.TryGetValue(premium, out var record) && record.IsCraftable
                            ? CraftingManager.GetCardValue(cardId, premium, record.VariantId)?.GetSellValue() ?? 0 : 0;
                    }

                    int keep = !extra ? 0 : first.Rarity == TAG_RARITY.LEGENDARY ? 1 : 2;
                    var kept = Premiums.ToDictionary(x => x, x => 0);
                    int left = keep;
                    foreach (var premium in Premiums.Where(x => sell[x] <= 0).Concat(keepOrder.Where(x => sell[x] > 0)))
                    {
                        int n = Math.Min(owned[premium], left);
                        kept[premium] += n;
                        left -= n;
                    }
                    string keptText = string.Join("、", Premiums.Where(x => kept[x] > 0).Select(x => $"{PremiumName(x)} {kept[x]}"));

                    EntityDef def = null;
                    int maxGames = GetMaxGames(entry, out string gamesKey);
                    List<KeyValuePair<string, int>> decks = null;
                    foreach (var premium in Premiums)
                    {
                        int count = owned[premium] - kept[premium];
                        if (count <= 0 || sell[premium] <= 0) continue;
                        if (def == null)
                        {
                            def = first.GetEntityDef();
                            decks = new List<KeyValuePair<string, int>>();
                            if (gamesKey != null && entry.decks != null && entry.decks.TryGetValue(gamesKey, out var seasonDecks) && seasonDecks != null)
                                decks = seasonDecks.OrderByDescending(x => x.Value).ToList();
                        }
                        result.Add(new Candidate
                        {
                            CardId = cardId,
                            DbfId = dbfId,
                            Name = first.Name,
                            Premium = premium,
                            Owned = owned[premium],
                            Count = count,
                            NormalCount = owned[TAG_PREMIUM.NORMAL],
                            GoldenCount = owned[TAG_PREMIUM.GOLDEN],
                            SignatureCount = owned[TAG_PREMIUM.SIGNATURE],
                            DiamondCount = owned[TAG_PREMIUM.DIAMOND],
                            SellValue = sell[premium],
                            Used = used,
                            Keep = keep,
                            KeptText = keptText,
                            Rarity = first.Rarity,
                            Set = first.Set,
                            CardType = def?.GetCardType() ?? TAG_CARDTYPE.INVALID,
                            Cost = def?.GetCost() ?? 0,
                            Stats = GetStats(def),
                            Text = GetText(def),
                            MaxGames = maxGames,
                            GamesKey = gamesKey,
                            Decks = decks
                        });
                    }
                }
                return result;
            }
        }

        // /disenchant 页面自己的设置，存在 BepInEx/config/HsDisenchant.json，不放进 HsMod 的通用设置里
        public static class DisenchantSettings
        {
            public const string FileName = "HsDisenchant.json";

            public const string ScopeExtra = "extra";   // 多余张数
            public const string ScopeAll = "all";       // 用得很少

            public class Values
            {
                public int minGames = 0;
                public string scope = null;          // ScopeExtra 或 ScopeAll
                public string keepFirst = "GOLDEN";  // 多余张数优先保留的版本：NORMAL、GOLDEN、SIGNATURE、DIAMOND
                public bool allCards = false;        // 旧版设置（true：所有没用的卡，即现在的“用得很少”；false：金卡），只在没有 scope 时用来换算
            }

            private static readonly object settingsLock = new object();
            private static Values cached = null;

            public static string FilePath => Path.Combine(BepInEx.Paths.ConfigPath, FileName);

            private static Values Normalize(Values values)
            {
                values = values ?? new Values();
                string scope = values.scope == ScopeExtra || values.scope == ScopeAll ? values.scope : (values.allCards ? ScopeAll : ScopeExtra);
                string keepFirst = Enum.TryParse(values.keepFirst, out TAG_PREMIUM premium) && UsedCards.Premiums.Contains(premium) ? premium.ToString() : "GOLDEN";
                return new Values { minGames = Math.Max(0, values.minGames), scope = scope, keepFirst = keepFirst, allCards = scope == ScopeAll };
            }

            public static Values Get()
            {
                lock (settingsLock)
                {
                    if (cached == null)
                    {
                        try
                        {
                            cached = File.Exists(FilePath) ? JsonConvert.DeserializeObject<Values>(File.ReadAllText(FilePath)) : null;
                        }
                        catch (Exception ex)
                        {
                            MyLogger(BepInEx.Logging.LogLevel.Warning, $"DisenchantSettings: {ex.Message}");
                        }
                        cached = Normalize(cached);
                    }
                    return Normalize(cached);
                }
            }

            public static void Save(Values values)
            {
                lock (settingsLock)
                {
                    var clean = Normalize(values);
                    File.WriteAllText(FilePath, JsonConvert.SerializeObject(clean));
                    cached = clean;
                }
            }
        }

        // 分解没用的卡。网页提交的是用户在页面上确认过的那份清单（卡牌 ID + 版本 + 张数），
        // 真正的分解在主线程逐张进行：发出一张卡的请求后，等这张卡这个版本的服务器回复，再隔一段时间发下一张。
        public static class Disenchanter
        {
            private const float IntervalSeconds = 2f;
            private const float TimeoutSeconds = 15f;

            public class RequestedCard
            {
                public string id;
                public string premium;   // "NORMAL"、"GOLDEN"、"SIGNATURE" 或 "DIAMOND"
                public int count;        // 要分解的张数
            }

            private static readonly object stateLock = new object();
            private static List<RequestedCard> pendingRequest = null;
            private static readonly List<UsedCards.Candidate> queue = new List<UsedCards.Candidate>();   // 用 List 当队列：Queue<T> 在这里和 unstripped mscorlib 冲突
            private static bool waiting = false;
            private static string waitingCardId = null;
            private static TAG_PREMIUM waitingPremium = TAG_PREMIUM.NORMAL;
            private static string timedOutCardId = null;   // 超时后在收到这张卡的回复（或重启游戏）前不允许再分解
            private static TAG_PREMIUM timedOutPremium = TAG_PREMIUM.NORMAL;
            private static float waitStart = 0f;
            private static float nextSendTime = 0f;
            private static string lastSoldCardId = null;   // 同一张卡的不同版本是不同的行：等收藏数量更新后再发下一行
            private static TAG_PREMIUM lastSoldPremium = TAG_PREMIUM.NORMAL;
            private static int lastSoldRemaining = 0;      // 卖完后这个版本应该剩下的张数
            private static int waitingRemaining = 0;
            private static float lastSoldTime = 0f;
            private const float CollectionSyncSeconds = 10f;
            private static bool handlerRegistered = false;
            private static readonly List<string> results = new List<string>();

            public static bool IsRunning
            {
                get { lock (stateLock) return pendingRequest != null || queue.Count > 0 || waiting; }
            }

            public static string BlockedReason
            {
                get { lock (stateLock) return timedOutCardId == null ? null : $"{timedOutCardId}（{timedOutPremium}）的分解请求超时，还没收到服务器回复。为免记错结果，重启游戏前不能再分解。"; }
            }

            public static List<string> GetResults()
            {
                lock (stateLock) return new List<string>(results);
            }

            public static int Remaining
            {
                get { lock (stateLock) return queue.Count + (waiting ? 1 : 0) + (pendingRequest?.Count ?? 0); }
            }

            // 网页线程调用
            public static bool Request(List<RequestedCard> cards, out string message)
            {
                lock (stateLock)
                {
                    if (timedOutCardId != null)
                    {
                        message = BlockedReason;
                        return false;
                    }
                    if (pendingRequest != null || queue.Count > 0 || waiting)
                    {
                        message = "已经在分解中，请等当前任务结束。";
                        return false;
                    }
                    pendingRequest = cards;
                    results.Clear();
                }
                message = $"已提交：{cards.Count} 行。刷新页面查看进度。";
                MyLogger(BepInEx.Logging.LogLevel.Warning, $"Disenchant: {message}");
                return true;
            }

            private static void RegisterHandler()
            {
                if (handlerRegistered) return;
                Network.Get().RegisterNetHandler(PegasusUtil.BoughtSoldCard.PacketID.ID, new Network.NetHandler(OnCardSaleResult), null);
                handlerRegistered = true;
            }

            // 主线程每帧调用（Main.Update）
            public static void Update()
            {
                try
                {
                    float now = UnityEngine.Time.realtimeSinceStartup;
                    lock (stateLock)
                    {
                        if (pendingRequest != null) StartQueue();
                        if (waiting)
                        {
                            if (now - waitStart > TimeoutSeconds)
                            {
                                timedOutCardId = waitingCardId;
                                timedOutPremium = waitingPremium;
                                AddResult($"超时：{waitingCardId}（{waitingPremium}）没有收到服务器回复，已停止剩余 {queue.Count} 行。重启游戏前不能再分解。");
                                queue.Clear();
                                waiting = false;
                            }
                            return;
                        }
                        if (queue.Count == 0 || now < nextSendTime) return;
                        if (SceneMgr.Get()?.GetMode() != SceneMgr.Mode.COLLECTIONMANAGER)
                        {
                            AddResult($"已离开收藏界面，停止剩余 {queue.Count} 行。");
                            queue.Clear();
                            return;
                        }
                        var next = queue[0];
                        // 刚卖掉这张卡的另一个版本：收藏里的数量要等服务器另发通知才更新，
                        // 否则这一行会带着旧数量发出去被服务器拒绝。最多等 CollectionSyncSeconds 秒
                        if (next.CardId == lastSoldCardId && now - lastSoldTime < CollectionSyncSeconds
                            && CollectionManager.Get().GetOwnedCount(lastSoldCardId, lastSoldPremium) != lastSoldRemaining)
                            return;
                        queue.RemoveAt(0);
                        SendNext(next, now);
                        if (!waiting && queue.Count == 0) AddResult("结束。");
                    }
                }
                catch (Exception ex)
                {
                    MyLogger(BepInEx.Logging.LogLevel.Error, ex);
                    lock (stateLock)
                    {
                        AddResult($"出错，已停止：{ex.Message}");
                        queue.Clear();
                        pendingRequest = null;
                        if (waiting)
                        {
                            timedOutCardId = waitingCardId;
                            timedOutPremium = waitingPremium;
                        }
                        waiting = false;
                    }
                }
            }

            // 只分解用户确认过的行：每行都必须仍在当前清单里（按当前设置），且张数和页面上一致
            private static void StartQueue()
            {
                List<RequestedCard> requested = pendingRequest;
                pendingRequest = null;
                if (SceneMgr.Get()?.GetMode() != SceneMgr.Mode.COLLECTIONMANAGER)
                {
                    AddResult("请先进入收藏界面。");
                    return;
                }
                var file = UsedCards.Load();
                if (file == null)
                {
                    AddResult($"找不到 {UsedCards.FilePath}。");
                    return;
                }
                var settings = DisenchantSettings.Get();
                var current = UsedCards.GetCandidates(file, settings)
                    .GroupBy(x => $"{x.CardId}|{x.Premium}").ToDictionary(x => x.Key, x => x.First());
                foreach (var card in requested)
                {
                    if (card?.id != null && Enum.TryParse(card.premium, out TAG_PREMIUM premium)
                        && current.TryGetValue($"{card.id}|{premium}", out var candidate) && candidate.Count == card.count)
                        queue.Add(candidate);
                    else
                        AddResult($"跳过 {card?.id}（{card?.premium}）：已不在当前清单里，或张数和页面上不一致。");
                }
                RegisterHandler();
                AddResult($"开始：{queue.Count} 行。");
                if (queue.Count == 0) AddResult("结束。");
            }

            private static void SendNext(UsedCards.Candidate card, float now)
            {
                // 发之前按当前收藏和设置把这张卡重新算一遍：拥有张数、要分解的张数都和确认时一样才发
                CollectionManager collectionManager = CollectionManager.Get();
                int normal = collectionManager.GetOwnedCount(card.CardId, TAG_PREMIUM.NORMAL);
                int golden = collectionManager.GetOwnedCount(card.CardId, TAG_PREMIUM.GOLDEN);
                int signature = collectionManager.GetOwnedCount(card.CardId, TAG_PREMIUM.SIGNATURE);
                int diamond = collectionManager.GetOwnedCount(card.CardId, TAG_PREMIUM.DIAMOND);
                var file = UsedCards.Load();
                var fresh = file == null ? new List<UsedCards.Candidate>()
                    : UsedCards.GetCandidates(file, DisenchantSettings.Get(), card.CardId).Where(x => x.Premium == card.Premium).ToList();
                NetCache.CardValue value = CraftingManager.GetCardValue(card.CardId, card.Premium, 0);
                if (fresh.Count != 1 || fresh[0].Owned != card.Owned || fresh[0].Count != card.Count || value == null || value.GetSellValue() <= 0)
                {
                    string state = fresh.Count == 1 ? $"现有 {fresh[0].Owned} 张、可分解 {fresh[0].Count} 张" : "已不在清单里";
                    AddResult($"跳过 {card.Name}（{UsedCards.PremiumName(card.Premium)}）：{state}（确认时 {card.Owned} 张、分解 {card.Count} 张），分解价 {value?.GetSellValue()}。");
                    return;
                }
                CraftingPendingTransaction transaction = new CraftingPendingTransaction
                {
                    CardID = card.CardId,
                    Premium = card.Premium,
                    CardValueOverridden = value.IsOverrideActive(),
                    NormalDisenchantCount = card.Premium == TAG_PREMIUM.NORMAL ? card.Count : 0,
                    GoldenDisenchantCount = card.Premium == TAG_PREMIUM.GOLDEN ? card.Count : 0,
                    SignatureDisenchantCount = card.Premium == TAG_PREMIUM.SIGNATURE ? card.Count : 0,
                    DiamondDisenchantCount = card.Premium == TAG_PREMIUM.DIAMOND ? card.Count : 0
                };
                int expectedDustDelta = -(card.Count * value.GetSellValue());
                Network.Get().CraftingTransaction(transaction, expectedDustDelta, normal, golden, signature, diamond);
                waiting = true;
                waitingCardId = card.CardId;
                waitingPremium = card.Premium;
                waitingRemaining = card.Owned - card.Count;
                waitStart = now;
                MyLogger(BepInEx.Logging.LogLevel.Warning, $"Disenchant: {card.CardId} {card.Name} {card.Premium} 分解 {card.Count}/{card.Owned} 张，预计 {-expectedDustDelta} 尘（分解前 普通 {normal}，金卡 {golden}，异画 {signature}，钻石 {diamond}）");
            }

            // 只认我们正在等的那张卡、那个版本的回复，其他（手动合成/分解、一键全额分解）一律忽略
            private static void OnCardSaleResult()
            {
                Network.CardSaleResult result = Network.Get().GetCardSaleResult();
                lock (stateLock)
                {
                    if (result == null)
                    {
                        if (!waiting) return;
                        waiting = false;
                        timedOutCardId = waitingCardId;
                        timedOutPremium = waitingPremium;
                        AddResult($"失败：{waitingCardId} 收到空回复，已停止剩余 {queue.Count} 行。重启游戏前不能再分解。");
                        queue.Clear();
                        return;
                    }
                    if (!waiting && timedOutCardId != null && result.AssetName == timedOutCardId && result.Premium == timedOutPremium)
                    {
                        AddResult($"迟到的回复：{timedOutCardId} => {result.Action}。现在可以再次分解。");
                        timedOutCardId = null;
                        return;
                    }
                    if (!waiting || result.AssetName != waitingCardId || result.Premium != waitingPremium) return;
                    waiting = false;
                    nextSendTime = UnityEngine.Time.realtimeSinceStartup + IntervalSeconds;
                    if (result.Action == Network.CardSaleResult.SaleResult.CARD_WAS_SOLD)
                    {
                        lastSoldCardId = waitingCardId;
                        lastSoldPremium = waitingPremium;
                        lastSoldRemaining = waitingRemaining;
                        lastSoldTime = UnityEngine.Time.realtimeSinceStartup;
                        AddResult($"成功：{waitingCardId}（{waitingPremium}）");
                    }
                    else
                    {
                        AddResult($"失败：{waitingCardId}（{waitingPremium}）=> {result.Action}，已停止剩余 {queue.Count} 行。");
                        queue.Clear();
                    }
                    if (queue.Count == 0) AddResult("结束。");
                }
            }

            private static void AddResult(string text)
            {
                results.Add($"{DateTime.Now:HH:mm:ss} {text}");
                MyLogger(BepInEx.Logging.LogLevel.Warning, $"Disenchant: {text}");
            }
        }
    }
}
