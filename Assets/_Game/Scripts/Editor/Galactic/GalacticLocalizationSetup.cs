using System.Collections.Generic;
using AlienDefense.Meta;
using AlienDefense.Missions;
using AlienDefense.UI.Localization;
using UnityEditor;
using UnityEngine;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>Writes the English / Vietnamese table of the Galactic screens (Data/Meta/Localization) and plugs it into
    /// MetaContentCatalog. Mission titles / descriptions are generated from MissionCatalog (keys mission.&lt;id&gt;.title /
    /// .desc). Re-runnable; English stays the fallback for anything missing.</summary>
    public static partial class GalacticLocalizationSetup
    {
        public const string TablePath = "Assets/_Game/Data/Meta/Localization/GalacticText.asset";
        private const string MetaContentPath = "Assets/_Game/Data/Meta/MetaContentCatalog.asset";

        /// <summary>User decision (2026-11-20): the game ships English only. Vietnamese columns are written empty, so
        /// every Galactic screen falls back to English whatever LanguageCode the profile holds. Flip to true (and
        /// rerun this menu) only if Vietnamese is approved again - the Fredoka atlas must be re-baked first.</summary>
        private const bool ShipVietnamese = false;

        [MenuItem("AlienDefense/Galactic/1b. Setup Galactic Texts (English)")]
        public static void SetupMenu() => Debug.Log(Setup());

        public static string Setup()
        {
            GalacticDataSetup.EnsureFolder("Assets/_Game/Data/Meta/Localization");
            var table = AssetDatabase.LoadAssetAtPath<LocalizationTable>(TablePath);
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<LocalizationTable>();
                AssetDatabase.CreateAsset(table, TablePath);
            }

            var e = new List<LocalizationTable.Entry>(320);
            void A(string key, string en, string vi) => e.Add(new LocalizationTable.Entry { Key = key, En = en, Vi = ShipVietnamese ? vi : string.Empty });

            // ---- common / menu
            A("common.continue", "CONTINUE", "TIẾP TỤC");
            A("common.gotit", "GOT IT", "ĐÃ HIỂU");
            A("common.retry", "RETRY", "THỬ LẠI");
            A("menu.directive", "DAILY ALIEN DIRECTIVE", "CHỈ THỊ ALIEN HẰNG NGÀY");
            A("menu.directive.claim", "Reward ready - tap to claim!", "Có thưởng - chạm để nhận!");
            A("menu.directive.done", "All daily directives complete!", "Đã hoàn thành mọi chỉ thị hôm nay!");
            A("menu.directive.donesub", "New directives at reset", "Chỉ thị mới sau khi làm mới");
            A("menu.rail.missions", "Missions", "Nhiệm vụ");
            A("menu.rail.ranks", "Ranks", "Xếp hạng");

            // ---- friends / public profiles / social privacy
            A("menu.rail.friends", "Friends", "Bạn bè");
            A("social.title", "FRIENDS", "BẠN BÈ");
            A("social.tab.friends", "FRIENDS", "BẠN BÈ");
            A("social.tab.add", "ADD", "THÊM");
            A("social.tab.requests", "REQUESTS", "LỜI MỜI");
            A("social.tab.blocked", "BLOCKED", "ĐÃ CHẶN");
            // ---- Social Phase 3: gifts, hall of honor, rank selector
            A("social.tab.gifts", "GIFTS", "QUÀ");
            A("social.gift.title", "Energy Gifts", "Quà năng lượng");
            A("social.gift.page.send", "SEND", "GỬI");
            A("social.gift.page.receive", "RECEIVE", "NHẬN");
            A("social.gift.page.receivecount", "RECEIVE ({0})", "NHẬN ({0})");
            A("social.gift.sentcount", "Sent today: {0}/{1}", "Đã gửi hôm nay: {0}/{1}");
            A("social.gift.claimcount", "Claimed {0}/{1}  -  Energy {2}/{3}", "Đã nhận {0}/{1}  -  Năng lượng {2}/{3}");
            A("social.gift.resets", "Resets in {0}", "Làm mới sau {0}");
            A("social.gift.sendall", "SEND ALL ({0})", "GỬI TẤT CẢ ({0})");
            A("social.gift.claimall", "CLAIM ALL ({0})", "NHẬN TẤT CẢ ({0})");
            A("social.gift.loading", "Opening the gift bay...", "Đang mở kho quà...");
            A("social.gift.empty.send", "Add friends to send them energy every day.", "Hãy kết bạn để gửi năng lượng mỗi ngày.");
            A("social.gift.empty.receive", "No gifts yet.\nFriends can send you +{0} energy every day.", "Chưa có quà.\nBạn bè có thể gửi bạn +{0} năng lượng mỗi ngày.");
            A("social.gift.row.sent", "Gift sent today", "Đã gửi quà hôm nay");
            A("social.gift.row.send", "Send +{0} energy", "Gửi +{0} năng lượng");
            A("social.gift.row.limit", "Daily limit reached", "Đã đạt giới hạn hôm nay");
            A("social.gift.btn.limit", "LIMIT", "GIỚI HẠN");
            A("social.row.power", "Power {0}", "Sức mạnh {0}");
            A("social.profile.progress.count", "{0} levels completed", "Đã hoàn thành {0} màn");
            A("social.gift.row.claimed", "Claimed", "Đã nhận");
            A("social.gift.row.expired", "Expired", "Đã hết hạn");
            A("social.gift.row.expires", "Expires in {0}", "Hết hạn sau {0}");
            A("social.gift.row.amount", "+{0} Energy", "+{0} Năng lượng");
            A("social.gift.btn.send", "SEND", "GỬI");
            A("social.gift.btn.sent", "SENT", "ĐÃ GỬI");
            A("social.gift.btn.claim", "CLAIM", "NHẬN");
            A("social.gift.toast.sent", "Energy gift sent to {0}!", "Đã gửi quà năng lượng cho {0}!");
            A("social.gift.toast.sentall", "{0} energy gifts sent!", "Đã gửi {0} quà năng lượng!");
            A("social.gift.toast.claimed", "+{0} energy received!", "Nhận được +{0} năng lượng!");
            A("social.gift.toast.full", "Energy full - the rest stays in your inbox.", "Năng lượng đã đầy - phần còn lại vẫn ở hộp quà.");
            A("social.gift.toast.limit", "Daily gift limit reached.", "Đã đạt giới hạn quà hôm nay.");
            A("social.err.giftsent", "You already sent this friend a gift today.", "Hôm nay bạn đã gửi quà cho người này.");
            A("social.err.giftsendlimit", "You have sent all your gifts for today.", "Bạn đã gửi hết quà hôm nay.");
            A("social.err.giftenergylimit", "You have received the maximum gift energy for today.", "Bạn đã nhận tối đa năng lượng quà hôm nay.");
            A("social.err.giftclaimlimit", "You have claimed all your gifts for today.", "Bạn đã nhận hết lượt quà hôm nay.");
            A("social.err.energyfull", "Your energy is full. The gift stays in your inbox.", "Năng lượng đã đầy. Quà vẫn được giữ trong hộp.");
            A("social.err.energyserver", "Gift energy can't be added to your online energy yet. Your gifts are kept.", "Chưa thể cộng quà vào năng lượng trực tuyến. Quà vẫn được giữ.");
            A("social.err.nothing", "Nothing to claim right now.", "Hiện không có gì để nhận.");
            A("social.err.notowned", "Not unlocked yet.", "Chưa mở khoá.");
            A("social.err.recovery", "Finishing earlier gifts. Try again in a moment.", "Đang hoàn tất quà trước đó. Thử lại sau giây lát.");
            A("social.err.giftinbox", "This friend's gift inbox is full.", "Hộp quà của người bạn này đã đầy.");
            A("social.err.giftpending", "The gift is on its way and will arrive shortly.", "Quà đang được gửi và sẽ tới ngay.");
            A("social.err.giftfriends", "Gifts can only be sent to friends.", "Chỉ có thể gửi quà cho bạn bè.");
            A("social.banner.gift", "ENERGY GIFT!", "QUÀ NĂNG LƯỢNG!");
            A("social.banner.gift.one", "A friend sent you energy. Tap to claim.", "Một người bạn đã gửi năng lượng. Chạm để nhận.");
            A("social.banner.gift.many", "{0} energy gifts are waiting. Tap to claim.", "{0} quà năng lượng đang chờ. Chạm để nhận.");
            A("honor.title", "HALL OF HONOR", "ĐẠI SẢNH VINH DANH");
            A("honor.tab.achievements", "ACHIEVEMENTS", "THÀNH TỰU");
            A("honor.tab.titles", "TITLES", "DANH HIỆU");
            A("honor.tab.frames", "FRAMES", "KHUNG");
            A("honor.cat.0", "ALL", "TẤT CẢ");
            A("honor.cat.1", "COMBAT", "CHIẾN ĐẤU");
            A("honor.cat.2", "CAMPAIGN", "CHIẾN DỊCH");
            A("honor.cat.3", "BASE", "CĂN CỨ");
            A("honor.cat.4", "SOCIAL", "XÃ HỘI");
            A("honor.btn.open", "HONORS", "VINH DANH");
            A("honor.btn.claim", "CLAIM", "NHẬN");
            A("honor.btn.equip", "EQUIP", "TRANG BỊ");
            A("honor.btn.equipped", "EQUIPPED", "ĐANG DÙNG");
            A("honor.btn.claimed", "DONE", "XONG");
            A("honor.btn.locked", "LOCKED", "CHƯA MỞ");
            A("honor.summary", "Achievements {0}/{1}  -  Titles {2}/{3}  -  Frames {4}/{5}", "Thành tựu {0}/{1}  -  Danh hiệu {2}/{3}  -  Khung {4}/{5}");
            A("honor.hint.achievements", "Pin up to 3 server-verified achievements to your public profile.", "Ghim tối đa 3 thành tựu đã xác minh lên hồ sơ công khai.");
            A("honor.hint.titles", "Titles are unlocked by the Galactic server from your progress. Everyone sees your title.", "Danh hiệu do máy chủ mở khoá theo tiến độ. Mọi người đều thấy danh hiệu của bạn.");
            A("honor.hint.frames", "Frames are unlocked by the Galactic server from your progress. Everyone sees your frame.", "Khung do máy chủ mở khoá theo tiến độ. Mọi người đều thấy khung của bạn.");
            A("honor.loading", "Loading your collection...", "Đang tải bộ sưu tập...");
            A("honor.unavailable", "Achievements are unavailable right now.", "Hiện chưa xem được thành tựu.");
            A("honor.empty", "No achievements in this category yet.", "Chưa có thành tựu trong mục này.");
            A("honor.default", "Owned by every commander", "Mọi chỉ huy đều có");
            A("honor.owned", "Unlocked", "Đã mở khoá");
            A("honor.claimed", "Reward claimed!", "Đã nhận thưởng!");
            A("honor.claimfail", "This reward cannot be claimed right now.", "Hiện chưa nhận được phần thưởng này.");
            A("honor.equipped", "{0} equipped!", "Đã trang bị {0}!");
            A("honor.pinfull", "Your showcase is full (3). Unpin one first.", "Tủ trưng bày đã đầy (3). Hãy bỏ ghim một mục trước.");
            A("honor.pinned", "Showcase updated.", "Đã cập nhật tủ trưng bày.");
            A("honor.reward", "Reward:", "Thưởng:");
            A("honor.reward.coins", "{0} Coins", "{0} Xu");
            A("honor.collection", "Available in Collection", "Có trong Bộ sưu tập");
            A("honor.reward.gems", "{0} Gems", "{0} Đá quý");
            A("honor.reward.item", "{0} x{1}", "{0} x{1}");
            A("honor.reward.title", "Title: {0}", "Danh hiệu: {0}");
            A("honor.reward.frame", "Frame: {0}", "Khung: {0}");
            A("honor.banner.title", "NEW TITLE UNLOCKED!", "MỞ KHOÁ DANH HIỆU MỚI!");
            A("honor.banner.frame", "NEW FRAME UNLOCKED!", "MỞ KHOÁ KHUNG MỚI!");
            A("honor.rarity.0", "COMMON", "THƯỜNG");
            A("honor.rarity.1", "RARE", "HIẾM");
            A("honor.rarity.2", "EPIC", "SỬ THI");
            A("honor.rarity.3", "LEGENDARY", "HUYỀN THOẠI");
            A("honor.rarity.4", "MYTHIC", "THẦN THOẠI");
            A("rank.chip.campaign", "CAMPAIGN", "CHIẾN DỊCH");
            A("rank.chip.power", "POWER", "SỨC MẠNH");
            A("rank.chip.zombies", "ZOMBIES", "ZOMBIE");
            A("rank.chip.week", "WEEK", "TUẦN");
            A("rank.chip.month", "MONTH", "THÁNG");
            A("rank.chip.alltime", "ALL-TIME", "MỌI LÚC");
            A("rank.cat.power", "COMBAT POWER", "SỨC CHIẾN ĐẤU");
            A("rank.cat.zombies", "ZOMBIE SLAYER", "DIỆT ZOMBIE");
            A("rank.cat.campaign", "CAMPAIGN", "CHIẾN DỊCH");
            A("rank.period.weekly", "WEEKLY", "TUẦN");
            A("rank.period.monthly", "MONTHLY", "THÁNG");
            A("rank.period.alltime", "ALL-TIME", "MỌI LÚC");
            A("rank.social.resets", "RESETS IN {0}", "LÀM MỚI SAU {0}");
            A("rank.social.live", "LIVE  -  SYNCED {0}", "TRỰC TIẾP  -  ĐỒNG BỘ {0}");
            A("rank.social.level", "Lv. {0}", "Cấp {0}");
            A("rank.social.hidden", "Hidden Commander", "Chỉ huy ẩn danh");
            A("rank.social.empty", "No commander is on this board yet. Play a battle to post your first score.", "Chưa có chỉ huy nào trên bảng. Hãy chơi một trận để ghi điểm đầu tiên.");
            A("rank.social.emptyfriends", "None of your friends is on this board yet.", "Chưa có bạn bè nào trên bảng này.");
            A("rank.social.unranked", "UNRANKED  -  play a battle while online to appear", "CHƯA XẾP HẠNG  -  hãy chơi khi trực tuyến để xuất hiện");
            A("rank.social.unknown", "Your place is not known right now", "Hiện chưa biết thứ hạng của bạn");
            A("rank.social.offlinemsg", "You are offline, so this ranking cannot load.", "Bạn đang ngoại tuyến nên không tải được bảng này.");
            A("alliance.status.short", "ALLIANCE", "LIÊN MINH");
            A("social.code.caption", "MY FRIEND CODE", "MÃ KẾT BẠN CỦA TÔI");
            A("social.code.loading", "Connecting...", "Đang kết nối...");
            A("social.btn.copy", "COPY", "SAO CHÉP");
            A("social.btn.share", "SHARE", "CHIA SẺ");
            A("social.btn.privacy", "PRIVACY", "RIÊNG TƯ");
            A("social.btn.search", "SEARCH", "TÌM");
            A("social.btn.profile", "PROFILE", "HỒ SƠ");
            A("social.btn.add", "ADD FRIEND", "KẾT BẠN");
            A("social.btn.sent", "REQUEST SENT", "ĐÃ GỬI");
            A("social.btn.accept", "ACCEPT", "ĐỒNG Ý");
            A("social.btn.decline", "DECLINE", "TỪ CHỐI");
            A("social.btn.cancel", "CANCEL", "HỦY");
            A("social.btn.cancelreq", "CANCEL REQUEST", "HỦY LỜI MỜI");
            A("social.btn.friends", "FRIENDS", "BẠN BÈ");
            A("social.btn.unblock", "UNBLOCK", "BỎ CHẶN");
            A("social.btn.unavailable", "UNAVAILABLE", "KHÔNG KHẢ DỤNG");
            A("social.btn.remove", "REMOVE", "XÓA");
            A("social.btn.block", "BLOCK", "CHẶN");
            A("social.btn.edit", "EDIT PROFILE", "SỬA HỒ SƠ");
            A("social.btn.editname", "EDIT NAME", "SỬA TÊN");
            A("social.menu.profile", "VIEW PROFILE", "XEM HỒ SƠ");
            A("social.menu.remove", "REMOVE FRIEND", "XÓA BẠN");
            A("social.menu.block", "BLOCK PLAYER", "CHẶN NGƯỜI CHƠI");
            A("social.friends.title", "My Friends", "Bạn của tôi");
            A("social.friends.count", "My Friends ({0})", "Bạn của tôi ({0})");
            A("social.friends.online", "{0} Online", "{0} Trực tuyến");
            A("social.filter.hint", "Filter your friends...", "Lọc bạn bè...");
            A("social.filter.none", "No friend matches that filter.", "Không có bạn nào khớp.");
            A("social.sort.name", "SORT: NAME", "XẾP: TÊN");
            A("social.sort.level", "SORT: LEVEL", "XẾP: CẤP");
            A("social.sort.power", "SORT: POWER", "XẾP: SỨC MẠNH");
            A("social.search.hint", "Search player name or Friend Code...", "Tìm tên người chơi hoặc mã kết bạn...");
            A("social.search.title", "Find commanders", "Tìm chỉ huy");
            A("social.search.results", "{0} commanders found", "Tìm thấy {0} chỉ huy");
            A("social.search.busy", "Scanning the galaxy...", "Đang quét thiên hà...");
            A("social.search.more", "Loading more...", "Đang tải thêm...");
            A("social.req.received", "RECEIVED ({0})", "ĐÃ NHẬN ({0})");
            A("social.req.sent", "SENT ({0})", "ĐÃ GỬI ({0})");
            A("social.req.hint", "Tap a commander to view their profile", "Chạm vào chỉ huy để xem hồ sơ");
            A("social.blocked.count", "Blocked players ({0})", "Người bị chặn ({0})");
            A("social.blocked.hint", "Blocked players can't find you or send you requests.", "Người bị chặn không thể tìm hay gửi lời mời cho bạn.");
            A("social.loading", "Contacting your friends...", "Đang liên lạc bạn bè...");
            A("social.empty.friends.btn", "ADD FRIENDS", "THÊM BẠN");
            A("social.empty.requests", "No pending friend requests.", "Không có lời mời nào.");
            A("social.empty.sent", "No sent requests.", "Chưa gửi lời mời nào.");
            A("social.empty.blocked", "You haven't blocked any players.", "Bạn chưa chặn ai.");
            A("social.row.wants", "Wants to be your friend", "Muốn kết bạn với bạn");
            A("social.row.pending", "Pending - waiting for an answer", "Đang chờ trả lời");
            A("social.row.blocked", "Blocked", "Đã chặn");
            A("social.row.private", "Private profile", "Hồ sơ riêng tư");
            A("social.state.online", "ONLINE", "TRỰC TUYẾN");
            A("social.state.offline", "OFFLINE", "NGOẠI TUYẾN");
            A("social.state.connecting", "CONNECTING...", "ĐANG KẾT NỐI...");
            A("social.state.unavailable", "UNAVAILABLE", "KHÔNG KHẢ DỤNG");
            A("social.offline.strip", "Offline - showing saved data. Actions are unavailable.", "Ngoại tuyến - đang hiện dữ liệu đã lưu.");
            A("social.presence.online", "Online", "Trực tuyến");
            A("social.presence.menu", "In Menu", "Trong menu");
            A("social.presence.battle", "In Battle", "Đang chiến đấu");
            A("social.presence.offline", "Offline", "Ngoại tuyến");
            A("social.presence.unknown", "Status unknown", "Không rõ trạng thái");
            A("social.level", "Lv. {0}", "Cấp {0}");
            A("social.level.none", "Lv. -", "Cấp -");
            A("social.unavailable", "Unavailable", "Không có");
            A("social.profile.title", "PLAYER PROFILE", "HỒ SƠ NGƯỜI CHƠI");
            A("social.profile.strap", "COMMANDER IDENTITY", "THẺ CHỈ HUY");
            A("social.profile.power", "COMBAT POWER", "SỨC MẠNH CHIẾN ĐẤU");
            A("social.profile.level", "Level {0}", "Cấp {0}");
            A("social.profile.levelval", "Level {0}", "Màn {0}");
            A("social.profile.nolevel", "None yet", "Chưa có");
            A("social.profile.unranked", "Unranked", "Chưa xếp hạng");
            A("social.profile.progress", "{0} / {1} levels completed", "Hoàn thành {0} / {1} màn");
            A("social.profile.loading", "Loading profile...", "Đang tải hồ sơ...");
            A("social.profile.private", "This commander keeps their statistics private.", "Chỉ huy này giữ kín thống kê.");
            A("social.profile.stale", "Saved copy - connect to update.", "Bản đã lưu - kết nối để cập nhật.");
            A("social.profile.commander", "Commander", "Chỉ huy");
            A("social.stat.campaign", "Campaign Cleared", "Chiến dịch đã qua");
            A("social.stat.rank", "Global Rank", "Hạng toàn cầu");
            A("social.stat.zombies", "Zombies Defeated", "Zombie đã diệt");
            A("social.stat.victories", "Total Victories", "Tổng chiến thắng");
            A("social.stat.achievements", "Achievements", "Thành tựu");
            A("social.stat.friends", "Friends", "Bạn bè");
            A("social.rel.sent", "Friend request sent", "Đã gửi lời mời");
            A("social.rel.friends", "You are friends", "Hai bạn là bạn bè");
            A("social.remove.title", "REMOVE FRIEND?", "XÓA BẠN?");
            A("social.remove.body", "{0} will be removed from your friends list. They will not be notified.", "{0} sẽ bị xóa khỏi danh sách bạn. Họ không được thông báo.");
            A("social.block.title", "BLOCK PLAYER?", "CHẶN NGƯỜI CHƠI?");
            A("social.block.body", "{0} won't be able to find you or send you requests. If you are friends, the friendship ends.", "{0} sẽ không thể tìm hay gửi lời mời cho bạn. Nếu là bạn bè, tình bạn kết thúc.");
            A("social.unblock.title", "UNBLOCK PLAYER?", "BỎ CHẶN?");
            A("social.unblock.body", "{0} will be able to find you and send you requests again. Your friendship is not restored.", "{0} có thể tìm và gửi lời mời cho bạn. Tình bạn không được khôi phục.");
            A("social.toast.refreshed", "Friends list updated.", "Đã cập nhật danh sách bạn.");
            A("social.toast.copied", "Friend Code copied.", "Đã sao chép mã kết bạn.");
            A("social.toast.copyfail", "The code could not be copied.", "Không sao chép được mã.");
            A("social.toast.invite", "Invitation copied.", "Đã sao chép lời mời.");
            A("social.toast.friends", "You and {0} are now friends!", "Bạn và {0} đã là bạn bè!");
            A("social.toast.sent", "Friend request sent.", "Đã gửi lời mời kết bạn.");
            A("social.toast.declined", "Request declined.", "Đã từ chối.");
            A("social.toast.cancelled", "Request cancelled.", "Đã hủy lời mời.");
            A("social.toast.removed", "Friend removed.", "Đã xóa bạn.");
            A("social.toast.blocked", "Player blocked.", "Đã chặn người chơi.");
            A("social.toast.unblocked", "Player unblocked.", "Đã bỏ chặn.");
            A("social.share.text", "Add me as a friend in {0}!\nMy Friend Code: {1}", "Kết bạn với mình trong {0} nhé!\nMã kết bạn: {1}");
            A("social.share.title", "Share Friend Code", "Chia sẻ mã kết bạn");
            A("social.banner.request", "NEW FRIEND REQUEST!", "LỜI MỜI KẾT BẠN MỚI!");
            A("social.banner.request.text", "{0} wants to be your friend", "{0} muốn kết bạn với bạn");
            A("social.banner.friend", "NEW FRIEND!", "BẠN MỚI!");
            A("social.banner.title", "FRIENDS", "BẠN BÈ");
            A("social.banner.problem", "FRIENDS", "BẠN BÈ");
            A("social.tile.friends", "Friends {0}", "Bạn bè {0}");
            A("social.tile.title", "Friends", "Bạn bè");
            A("social.privacy.title", "SOCIAL PRIVACY", "RIÊNG TƯ");
            A("social.privacy.t0", "Allow Friend Requests", "Cho phép lời mời");
            A("social.privacy.d0", "Other commanders can send you requests.", "Người khác có thể gửi lời mời.");
            A("social.privacy.t1", "Appear in Player Search", "Hiện trong tìm kiếm");
            A("social.privacy.d1", "Players can find you by name. Your Friend Code always works.", "Người khác tìm được bạn theo tên. Mã kết bạn luôn dùng được.");
            A("social.privacy.t2", "Show Online Status", "Hiện trạng thái trực tuyến");
            A("social.privacy.d2", "Friends see when you are online. Nobody else does.", "Chỉ bạn bè thấy khi bạn trực tuyến.");
            A("social.privacy.t3", "Profile Visibility", "Ai xem được hồ sơ");
            A("social.privacy.d3", "Who can see your level, power and statistics.", "Ai thấy cấp, sức mạnh và thống kê.");
            A("social.privacy.t4", "Public Name", "Tên công khai");
            A("social.privacy.d4", "Your Google name is never shown unless you choose it here.", "Tên Google không bao giờ hiện nếu bạn không chọn.");
            A("social.vis.0", "EVERYONE", "MỌI NGƯỜI");
            A("social.vis.1", "FRIENDS", "BẠN BÈ");
            A("social.vis.2", "PRIVATE", "RIÊNG TƯ");
            A("social.privacy.saving", "Saving...", "Đang lưu...");
            A("social.privacy.loading", "Loading your settings...", "Đang tải cài đặt...");
            A("social.privacy.failed", "Not saved. {0}", "Chưa lưu. {0}");
            A("social.privacy.saved", "Saved.", "Đã lưu.");
            A("social.on", "ON", "BẬT");
            A("social.off", "OFF", "TẮT");
            A("social.err.network", "You're offline. Connect to the internet and try again.", "Bạn đang ngoại tuyến. Hãy kết nối mạng rồi thử lại.");
            A("social.err.session", "Connecting to the Galactic Network. Please try again in a moment.", "Đang kết nối. Vui lòng thử lại sau.");
            A("social.err.notfound", "This commander is currently unavailable.", "Chỉ huy này hiện không khả dụng.");
            A("social.err.profile", "This profile is currently unavailable.", "Hồ sơ này hiện không khả dụng.");
            A("social.err.query", "Enter at least 3 letters, or a full Friend Code.", "Nhập ít nhất 3 chữ, hoặc mã đầy đủ.");
            A("social.err.already", "You are already friends.", "Hai bạn đã là bạn bè.");
            A("social.err.sent", "Friend request already sent.", "Đã gửi lời mời rồi.");
            A("social.err.gone", "That request is no longer available.", "Lời mời không còn nữa.");
            A("social.err.full", "Your friend list is full.", "Danh sách bạn đã đầy.");
            A("social.err.theirfull", "This commander's friend list is full.", "Danh sách bạn của họ đã đầy.");
            A("social.err.theirinbox", "This commander can't receive more requests right now.", "Họ không thể nhận thêm lời mời.");
            A("social.err.pending", "Too many requests are waiting. Cancel some first.", "Quá nhiều lời mời đang chờ.");
            A("social.err.blocklimit", "Your block list is full.", "Danh sách chặn đã đầy.");
            A("social.err.rate", "Too many requests. Try again later.", "Quá nhiều yêu cầu. Thử lại sau.");
            A("social.err.privacy", "This commander isn't accepting friend requests.", "Họ không nhận lời mời.");
            A("social.err.self", "That's you, Commander!", "Đó là bạn mà!");
            A("social.err.youblocked", "You blocked this player. Unblock them first.", "Bạn đã chặn người này.");
            A("social.err.busy", "Please wait...", "Vui lòng chờ...");
            A("social.err.disabled", "Friends aren't available in this version.", "Bạn bè chưa có trong phiên bản này.");
            A("social.err.generic", "Unable to connect. Please try again.", "Không kết nối được. Thử lại.");
            A("social.empty.friends", "Your galaxy is a little quiet.\nAdd some friends!", "Thiên hà của bạn hơi vắng.\nHãy thêm bạn bè!");
            A("social.empty.search", "No players found.\nTry another name or Friend Code.", "Không tìm thấy ai.\nThử tên hoặc mã khác.");
            A("social.search.idle", "Search by Friend Code, by full name with tag\n(Nova#12345), or by the beginning of a name.", "Tìm theo mã kết bạn, tên kèm số\n(Nova#12345), hoặc phần đầu của tên.");

            // ---- missions screen
            A("missions.title", "GALACTIC MISSIONS", "NHIỆM VỤ THIÊN HÀ");
            A("missions.tab.daily", "DAILY", "HẰNG NGÀY");
            A("missions.tab.weekly", "WEEKLY", "HẰNG TUẦN");
            A("missions.tab.campaign", "CAMPAIGN", "CHIẾN DỊCH");
            A("missions.tab.honors", "HONORS", "VINH DANH");
            A("missions.cat.daily", "DAILY", "HẰNG NGÀY");
            A("missions.cat.weekly", "WEEKLY", "HẰNG TUẦN");
            A("missions.cat.campaign", "CAMPAIGN", "CHIẾN DỊCH");
            A("missions.cat.legacy", "LEGACY", "NHIỆM VỤ CŨ");
            A("missions.empty", "No missions here yet.", "Chưa có nhiệm vụ.");
            A("missions.proposed", "Proposed balance", "Số liệu đề xuất");
            A("missions.resets", "Resets in {0}", "Làm mới sau {0}");
            A("missions.completed", "Completed {0}/{1}", "Hoàn thành {0}/{1}");
            A("missions.daily.header", "TODAY'S GALACTIC OBJECTIVES", "MỤC TIÊU THIÊN HÀ HÔM NAY");
            A("missions.weekly.header", "THIS WEEK'S OPERATIONS", "CHIẾN DỊCH TUẦN NÀY");
            A("missions.claims", "{0} rewards ready to claim  -  {1} pts", "{0} phần thưởng sẵn sàng  -  {1} điểm");
            A("missions.nextcapsule", "Next capsule: {0} pts ({1} to go)", "Capsule tiếp theo: {0} điểm (còn {1})");
            A("missions.allcapsules", "All capsules reached this period!", "Đã đạt mọi capsule kỳ này!");
            A("missions.claimall", "CLAIM ALL ({0})", "NHẬN HẾT ({0})");
            A("missions.track", "GALACTIC REWARD TRACK", "ĐƯỜNG THƯỞNG THIÊN HÀ");
            A("missions.track.points", "{0} / {1} pts", "{0} / {1} điểm");
            A("missions.ring.done", "DONE", "XONG");
            A("missions.state.claimed", "CLAIMED", "ĐÃ NHẬN");
            A("missions.state.locked", "LOCKED", "ĐANG KHÓA");
            A("missions.state.ready", "READY TO CLAIM", "SẴN SÀNG NHẬN");
            A("missions.state.progress", "IN PROGRESS", "ĐANG TIẾN HÀNH");
            A("missions.lock.req", "Clear Level {0} to unlock", "Vượt Level {0} để mở khóa");
            A("missions.lock.generic", "Locked", "Đang khóa");
            A("missions.secret", "Secret Honor", "Vinh danh bí mật");
            A("missions.secret.desc", "Keep defending the galaxy to reveal it.", "Tiếp tục bảo vệ thiên hà để khám phá.");
            A("missions.legacy.title", "Daily Quest (previous system)", "Nhiệm vụ ngày (hệ thống cũ)");
            A("missions.legacy.desc", "Completed before the mission update - your reward is kept.", "Hoàn thành trước bản cập nhật - phần thưởng được giữ nguyên.");
            A("missions.claimfail", "CLAIM FAILED", "NHẬN THẤT BẠI");
            A("missions.claimfail.desc", "This reward is misconfigured. Nothing was lost - try again later.", "Phần thưởng cấu hình lỗi. Không mất gì - hãy thử lại sau.");
            A("missions.chapters.summary", "CAMPAIGN CHAPTERS  -  {0}/{1} mastered", "CHƯƠNG CHIẾN DỊCH  -  thành thạo {0}/{1}");
            A("missions.chapters.short", "Chapters mastered {0}/{1}", "Chương thành thạo {0}/{1}");
            A("missions.chapter.progress", "{0}/{1} complete", "Hoàn thành {0}/{1}");
            A("missions.chapter.mastered", "MASTERED", "ĐÃ THÀNH THẠO");
            A("missions.chapter.stamp", "MASTERED", "THÀNH THẠO");
            A("missions.chapter.current", "CURRENT", "HIỆN TẠI");
            A("missions.chapter.jump", "CURRENT", "HIỆN TẠI");
            A("missions.chapter.mastered.title", "CHAPTER MASTERED!", "ĐÃ THÀNH THẠO CHƯƠNG!");
            A("missions.chapter.mastered.desc", "Chapter {0} - {1}: every mission complete.", "Chương {0} - {1}: đã hoàn thành mọi nhiệm vụ.");
            A("missions.legendary", "LEGENDARY HONOR!", "VINH DANH HUYỀN THOẠI!");
            A("missions.honors.title", "GALACTIC HONORS", "VINH DANH THIÊN HÀ");
            A("missions.honors.summary", "Honor tiers unlocked {0}/{1}", "Bậc vinh danh đã mở {0}/{1}");
            A("missions.honors.complete", "COMPLETE", "HOÀN TẤT");
            A("missions.tierline", "CURRENT TIER: {0}   NEXT: {1}", "BẬC HIỆN TẠI: {0}   TIẾP THEO: {1}");
            A("missions.progress", "Progress: {0} / {1}", "Tiến độ: {0} / {1}");
            A("missions.target", "Target: {0}", "Mục tiêu: {0}");
            A("tier.bronze", "BRONZE", "ĐỒNG");
            A("tier.silver", "SILVER", "BẠC");
            A("tier.gold", "GOLD", "VÀNG");
            A("tier.legendary", "LEGENDARY", "HUYỀN THOẠI");
            A("tier.none", "NOT EARNED", "CHƯA ĐẠT");
            A("tier.max", "MAX", "TỐI ĐA");
            A("reward.coins", "Coins", "Xu");
            A("reward.gems", "Gems", "Kim cương");
            A("notify.mission", "MISSION COMPLETE!", "HOÀN THÀNH NHIỆM VỤ!");
            A("notify.honor", "ACHIEVEMENT UNLOCKED!", "MỞ KHÓA THÀNH TỰU!");
            A("notify.ready", "{0} - reward ready to claim", "{0} - có thể nhận thưởng");
            A("notify.best", "NEW PERSONAL BEST!", "KỶ LỤC CÁ NHÂN MỚI!");
            A("notify.best.desc", "Level {0}: +{1:N0} ranking points", "Level {0}: +{1:N0} điểm xếp hạng");

            string[] chapterEn = { "First Contact", "Farm Guardian", "Tropical Defender", "City Protector", "Atlantis Guardian" };
            string[] chapterVi = { "Tiếp Xúc Đầu Tiên", "Hộ Vệ Nông Trại", "Phòng Thủ Nhiệt Đới", "Bảo Vệ Thành Phố", "Hộ Vệ Atlantis" };
            string[] themeEn = { "Green Hills", "Zombie Farm", "Tropical Beach", "Futuristic City", "Ancient Underwater City" };
            string[] themeVi = { "Đồi Xanh", "Nông Trại Zombie", "Bãi Biển Nhiệt Đới", "Thành Phố Tương Lai", "Thành Phố Cổ Dưới Biển" };
            for (int i = 0; i < 5; i++)
            {
                A("chapter." + (i + 1) + ".title", chapterEn[i], chapterVi[i]);
                A("chapter." + (i + 1) + ".theme", themeEn[i], themeVi[i]);
            }

            // ---- rankings
            A("rank.title", "GALACTIC RANKINGS", "BẢNG XẾP HẠNG THIÊN HÀ");
            A("rank.tab.personal", "PERSONAL", "CÁ NHÂN");
            A("rank.tab.global", "GLOBAL", "TOÀN CẦU");
            A("rank.tab.friends", "FRIENDS", "BẠN BÈ");
            A("rank.refresh", "REFRESH", "LÀM MỚI");
            A("rank.edit", "EDIT", "SỬA");
            A("rank.status.offline", "OFFLINE  -  PERSONAL RECORDS", "NGOẠI TUYẾN  -  THÀNH TÍCH CÁ NHÂN");
            A("rank.status.connecting", "CONNECTING...", "ĐANG KẾT NỐI...");
            A("rank.status.notconnected", "GLOBAL NETWORK NOT CONNECTED", "CHƯA KẾT NỐI MẠNG TOÀN CẦU");
            A("rank.status.error", "CONNECTION LOST", "MẤT KẾT NỐI");
            A("rank.status.online", "ONLINE  -  GLOBAL RANKINGS", "TRỰC TUYẾN  -  XẾP HẠNG TOÀN CẦU");
            A("rank.global.connecting", "SCANNING GALACTIC NETWORK", "ĐANG QUÉT MẠNG THIÊN HÀ");
            A("rank.global.title", "GLOBAL NETWORK NOT CONNECTED", "CHƯA KẾT NỐI MẠNG TOÀN CẦU");
            A("rank.global.msg", "Online rankings are not activated in this build. No other players are shown and nothing is invented. Your victories keep counting in Personal Records.",
                "Bảng xếp hạng trực tuyến chưa được kích hoạt trong bản này. Không hiển thị người chơi khác và không có dữ liệu giả. Các chiến thắng của bạn vẫn được ghi vào Thành tích cá nhân.");
            A("rank.global.timeout", "SERVER DID NOT ANSWER", "MÁY CHỦ KHÔNG PHẢN HỒI");
            A("rank.global.error", "NETWORK ERROR", "LỖI MẠNG");
            A("rank.global.retry", "Check your connection and try again.", "Kiểm tra kết nối rồi thử lại.");
            A("rank.global.empty", "NO RANKINGS YET", "CHƯA CÓ XẾP HẠNG");
            A("rank.global.emptymsg", "Be the first commander on the board.", "Hãy là chỉ huy đầu tiên trên bảng.");
            A("rank.global.row", "Level {0} cleared  -  {1} perfect", "Đã vượt Level {0}  -  {1} hoàn hảo");
            A("rank.friends.title", "FRIENDS RANKING UNAVAILABLE", "CHƯA CÓ XẾP HẠNG BẠN BÈ");
            A("rank.personal.podium", "TOP 3 PERSONAL LEVEL RECORDS", "TOP 3 KỶ LỤC LEVEL CÁ NHÂN");
            A("rank.personal.list", "YOUR LEVEL RECORDS", "KỶ LỤC CÁC LEVEL CỦA BẠN");
            A("rank.personal.best", "Best: Level {0}  {1:N0} pts", "Tốt nhất: Level {0}  {1:N0} điểm");
            A("rank.personal.nobest", "Best: no record yet", "Tốt nhất: chưa có kỷ lục");
            A("rank.personal.empty", "No records yet - win a campaign level to start your Personal Records.", "Chưa có kỷ lục - hãy thắng một level chiến dịch để bắt đầu Thành tích cá nhân.");
            A("rank.visibility.public", "PUBLIC", "CÔNG KHAI");
            A("rank.visibility.private", "PRIVATE", "RIÊNG TƯ");
            A("rank.campaignscore", "CAMPAIGN SCORE", "ĐIỂM CHIẾN DỊCH");
            A("rank.highest", "Level {0} cleared", "Đã vượt Level {0}");
            A("rank.perfects", "{0} Perfect Clears", "{0} lần hoàn hảo");
            A("rank.levelshort", "LEVEL {0}", "LEVEL {0}");
            A("rank.levelname", "Level {0} - {1}", "Level {0} - {1}");
            A("rank.row.detail", "{0}% HP best  -  {1} wins", "HP tốt nhất {0}%  -  {1} trận thắng");
            A("rank.row.perfect", "{0} perfect", "{0} hoàn hảo");
            A("rank.row.improved", "Previous best {0:N0}  (+{1:N0})", "Kỷ lục trước {0:N0}  (+{1:N0})");
            A("rank.row.earlier", "Recorded from earlier campaign progress", "Ghi nhận từ tiến độ chiến dịch trước đây");
            A("rank.row.last", "Last win {0}", "Thắng gần nhất {0}");
            A("rank.newrecord", "NEW RECORD", "KỶ LỤC MỚI");
            A("rank.podium.open", "AWAITING COMMANDER", "ĐANG CHỜ CHỈ HUY");
            A("rank.history.summary", "Best {0:N0}  -  {1}% HP  -  {2} wins  -  {3} perfect", "Tốt nhất {0:N0}  -  {1}% HP  -  {2} thắng  -  {3} hoàn hảo");
            A("rank.history.prev", "Previous best {0:N0}  (+{1:N0})", "Kỷ lục trước {0:N0}  (+{1:N0})");
            A("rank.history.earlier", "Earlier victory (before records)", "Chiến thắng trước đây (trước khi ghi kỷ lục)");
            A("rank.history.empty", "No runs recorded yet.", "Chưa ghi nhận lượt chơi nào.");
            A("rank.history.runs", "BEST RUNS", "LƯỢT CHƠI TỐT NHẤT");
            A("rank.profile.title", "COMMANDER PROFILE", "HỒ SƠ CHỈ HUY");
            A("rank.profile.rank", "Global rank #{0}", "Hạng toàn cầu #{0}");
            A("rank.profile.offline", "Global rank: not connected", "Hạng toàn cầu: chưa kết nối");
            A("rank.profile.source", "PERSONAL RECORDS - OFFLINE", "THÀNH TÍCH CÁ NHÂN - NGOẠI TUYẾN");
            A("rank.profile.sourceon", "GLOBAL PROFILE", "HỒ SƠ TOÀN CẦU");
            A("rank.profile.honors", "HONORS", "VINH DANH");
            A("rank.profile.records", "BEST RECORDS", "KỶ LỤC TỐT NHẤT");
            A("rank.profile.empty", "No public records yet - win a level to set your first record.", "Chưa có kỷ lục - hãy thắng một level để lập kỷ lục đầu tiên.");
            A("rank.stat.score", "Campaign Score", "Điểm chiến dịch");
            A("rank.stat.level", "Campaign Progress", "Tiến độ chiến dịch");
            A("rank.stat.levelval", "Level {0}", "Level {0}");
            A("rank.stat.wins", "Victories", "Chiến thắng");
            A("rank.stat.perfect", "Perfect Clears", "Lần hoàn hảo");
            A("rank.stat.honors", "Honors", "Vinh danh");
            A("rank.stat.season", "Season Rank", "Hạng mùa giải");
            A("rank.stat.noseason", "Not started", "Chưa bắt đầu");
            A("rank.name.hint", "3-18 characters: letters, numbers, _ and single spaces", "3-18 ký tự: chữ (không dấu), số, _ và một khoảng trắng");
            A("rank.name.save", "SAVE", "LƯU");
            A("rank.name.saved", "Nickname saved on this device.", "Đã lưu biệt danh trên thiết bị này.");
            A("rank.name.saved.online", "Nickname saved. The server checks it before it appears publicly.", "Đã lưu biệt danh. Máy chủ sẽ kiểm duyệt trước khi hiển thị công khai.");
            A("rank.name.invalid", "That nickname is not allowed.", "Biệt danh này không hợp lệ.");
            A("rank.privacy.title", "PUBLIC LEADERBOARD VISIBILITY", "HIỂN THỊ TRÊN BẢNG XẾP HẠNG CÔNG KHAI");
            A("rank.privacy.synced", "Updated on the leaderboard server.", "Đã cập nhật trên máy chủ xếp hạng.");
            A("rank.privacy.pending", "Saved on this device - NOT synced yet (online rankings are not connected).", "Đã lưu trên thiết bị - CHƯA đồng bộ (bảng xếp hạng trực tuyến chưa kết nối).");
            A("rank.privacy.saved", "Saved on this device.", "Đã lưu trên thiết bị này.");
            A("rank.privacy.publicexplain", "PUBLIC: when online rankings launch, your nickname, avatar and campaign score can appear in public rankings and you can earn season rank rewards.",
                "CÔNG KHAI: khi bảng xếp hạng trực tuyến ra mắt, biệt danh, avatar và điểm chiến dịch của bạn có thể xuất hiện công khai và bạn có thể nhận thưởng xếp hạng mùa giải.");
            A("rank.privacy.privateexplain", "PRIVATE: you will not appear in public rankings (and cannot earn public rank rewards). Personal Records keep working.",
                "RIÊNG TƯ: bạn sẽ không xuất hiện trên bảng công khai (và không nhận thưởng xếp hạng công khai). Thành tích cá nhân vẫn hoạt động.");
            A("rank.help.title", "HOW RANKING WORKS", "CÁCH TÍNH XẾP HẠNG");
            A("rank.help.levelpoints", "Level points:", "Điểm level:");
            A("rank.help.run", "<b>Run score</b> = level points + {0} per % base HP left + {1} for a Perfect Clear (base untouched).",
                "<b>Điểm lượt chơi</b> = điểm level + {0} cho mỗi % HP căn cứ còn lại + {1} nếu Hoàn hảo (căn cứ không mất máu).");
            A("rank.help.example", "Example: Level 3 won with 82% HP = 1800 + 820 = {0}.", "Ví dụ: thắng Level 3 với 82% HP = 1800 + 820 = {0}.");
            A("rank.help.campaign", "<b>Campaign score</b> = the sum of your BEST run on each level. Replaying an easy level can never raise it above that level's best.",
                "<b>Điểm chiến dịch</b> = tổng lượt TỐT NHẤT ở mỗi level. Chơi lại level dễ không thể làm tăng vượt kỷ lục của level đó.");
            A("rank.help.ties", "<b>Ties</b>: higher level cleared, then more Perfect Clears, then whoever reached it first.",
                "<b>Bằng điểm</b>: ưu tiên level cao hơn, rồi nhiều lần Hoàn hảo hơn, rồi người đạt trước.");
            A("rank.help.offline", "<b>This build</b>: online rankings are not connected, so you see your own verified victories (Personal Records).",
                "<b>Bản này</b>: bảng xếp hạng trực tuyến chưa kết nối, bạn đang xem các chiến thắng đã xác thực của chính mình (Thành tích cá nhân).");
            A("rank.help.proposed", "Score formula: PROPOSED - pending approval.", "Công thức điểm: ĐỀ XUẤT - chờ phê duyệt.");
            A("season.title.none", "GALACTIC SEASON  -  NOT STARTED", "MÙA GIẢI THIÊN HÀ  -  CHƯA BẮT ĐẦU");
            A("season.none", "Seasons, rank tiers and season rewards start when online rankings launch. No countdown runs until a real season exists.",
                "Mùa giải, bậc xếp hạng và thưởng mùa giải bắt đầu khi bảng xếp hạng trực tuyến ra mắt. Không có đồng hồ đếm ngược khi chưa có mùa giải thật.");
            A("season.title.live", "GALACTIC SEASON {0}", "MÙA GIẢI THIÊN HÀ {0}");
            A("season.endsin", "Ends in {0}d {1}h", "Kết thúc sau {0} ngày {1} giờ");
            A("season.tiers", "SEASON RANK TIERS (PROPOSED)", "BẬC XẾP HẠNG MÙA GIẢI (ĐỀ XUẤT)");
            // 1-5 = point tiers, 6 = Top 100 position, 7 = Top 10 position (SeasonRules.PositionTitle).
            string[] tierEn = { "Bronze Commander", "Silver Commander", "Gold Commander", "Platinum Commander", "Diamond Commander", "Galactic Elite", "Cosmic Legend" };
            string[] tierVi = { "Chỉ Huy Đồng", "Chỉ Huy Bạc", "Chỉ Huy Vàng", "Chỉ Huy Bạch Kim", "Chỉ Huy Kim Cương", "Tinh Anh Thiên Hà", "Huyền Thoại Vũ Trụ" };
            for (int i = 0; i < 7; i++) A("season.tier." + (i + 1), tierEn[i], tierVi[i]);
            A("season.tier.0", "Unranked", "Chưa xếp hạng");
            A("season.status.live", "SEASON {0}  -  ENDS IN {1}d {2}h", "MÙA {0}  -  KẾT THÚC SAU {1} NGÀY {2} GIỜ");
            A("rank.status.season.loading", "GALACTIC SEASON  -  SYNCING", "MÙA GIẢI THIÊN HÀ  -  ĐANG ĐỒNG BỘ");
            A("season.points", "{0:N0} pts", "{0:N0} điểm");

            // ---- Galactic Alliance (friends)
            A("alliance.title", "GALACTIC ALLIANCE", "LIÊN MINH THIÊN HÀ");
            A("alliance.open", "ALLIANCE", "LIÊN MINH");
            A("alliance.code.caption", "YOUR FRIEND CODE", "MÃ KẾT BẠN CỦA BẠN");
            A("alliance.copy", "COPY", "SAO CHÉP");
            A("alliance.send", "SEND", "GỬI");
            A("alliance.confirm", "CONFIRM", "XÁC NHẬN");
            A("alliance.cancelconfirm", "CANCEL", "HỦY");
            A("alliance.status.empty", "GALACTIC ALLIANCE  -  NO ALLIES YET", "LIÊN MINH  -  CHƯA CÓ ĐỒNG MINH");
            A("alliance.status.one", "GALACTIC ALLIANCE  -  1 ALLY", "LIÊN MINH  -  1 ĐỒNG MINH");
            A("alliance.filter.alltime", "ALL-TIME", "MỌI THỜI ĐẠI");
            A("alliance.filter.season", "SEASON", "MÙA");
            A("alliance.status.seasonsuffix", "  -  SEASON", "  -  MÙA");
            A("alliance.sticky.noseason", "No season points yet - win a level this season", "Chưa có điểm mùa - hãy thắng một màn trong mùa này");
            A("season.btn.rewards", "REWARDS", "PHẦN THƯỞNG");
            A("season.btn.legacy", "LEGACY", "LỊCH SỬ");
            A("rewards.title", "GALACTIC SEASON REWARDS", "PHẦN THƯỞNG MÙA GIẢI");
            A("legacy.title", "GALACTIC LEGACY ARCHIVE", "KHO LƯU TRỮ DI SẢN");
            A("dossier.title", "ALIEN COMMANDER DOSSIER", "HỒ SƠ CHỈ HUY");
            A("promo.caption", "RANK PROMOTED", "THĂNG HẠNG");
            A("promo.continue", "CONTINUE", "TIẾP TỤC");
            A("alliance.status.live", "GALACTIC ALLIANCE  -  {0} ALLIES", "LIÊN MINH  -  {0} ĐỒNG MINH");
            A("alliance.row.noscore", "Ally  -  no score yet", "Đồng minh  -  chưa có điểm");
            A("alliance.sticky.you", "Your place in the alliance", "Vị trí của bạn trong liên minh");
            A("alliance.sticky.none", "No verified score yet - win a level online", "Chưa có điểm xác thực - hãy thắng một màn khi online");
            A("alliance.empty", "No allies yet. Share your friend code or enter a commander's code above.", "Chưa có đồng minh. Chia sẻ mã của bạn hoặc nhập mã của chỉ huy khác.");
            A("season.tonext", "{0:N0} to {1}", "còn {0:N0} tới {1}");

            AddPhase4Texts(A); // Phase 4: events, game modes, onboarding (GalacticLocalizationSetup.Phase4.cs)
            AddPhase5Texts(A); // Phase 5: clans, arena, season pass (GalacticLocalizationSetup.Phase5.cs)
            int missions = AddMissionTexts(A);
            table.EditorSet(e);
            EditorUtility.SetDirty(table);
            var meta = AssetDatabase.LoadAssetAtPath<MetaContentCatalog>(MetaContentPath);
            if (meta != null)
            {
                var so = new SerializedObject(meta);
                so.FindProperty("_galacticText").objectReferenceValue = table;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(meta);
            }

            AssetDatabase.SaveAssets();
            return "[GalacticLocalization] " + e.Count + " keys (" + (ShipVietnamese ? "EN + VI" : "EN only") + "), " + missions + " missions; wired=" + (meta != null);
        }

        private static readonly Dictionary<string, string> TitleVi = new Dictionary<string, string>
        {
            { "Zombie Hunter", "Thợ Săn Zombie" }, { "Energy Collector", "Thu Thập Năng Lượng" }, { "Tower Engineer", "Kỹ Sư Tháp" },
            { "Tower Upgrader", "Nâng Cấp Tháp" }, { "Alien Defender", "Hộ Vệ Alien" }, { "Boss Slayer", "Diệt Trùm" },
            { "Perfect Guardian", "Hộ Vệ Hoàn Hảo" }, { "Mission Specialist", "Chuyên Gia Nhiệm Vụ" },
            { "Zombie Extermination", "Tiêu Diệt Zombie" }, { "Tower Mastery", "Bậc Thầy Xây Tháp" }, { "Tower Tuning", "Tinh Chỉnh Tháp" },
            { "Campaign Defender", "Hộ Vệ Chiến Dịch" }, { "Boss Hunter", "Săn Trùm" }, { "Perfect Defense", "Phòng Thủ Hoàn Hảo" },
            { "Energy Specialist", "Chuyên Gia Năng Lượng" }, { "Base Development", "Phát Triển Căn Cứ" },
            { "First Victory", "Chiến Thắng Đầu Tiên" }, { "Zombie Exterminator", "Kẻ Hủy Diệt Zombie" }, { "Master Builder", "Bậc Thầy Xây Dựng" },
            { "Perfect Commander", "Chỉ Huy Hoàn Hảo" }, { "Boss Destroyer", "Kẻ Hạ Gục Trùm" }, { "Galactic Collector", "Nhà Sưu Tầm Thiên Hà" },
            { "UFO Engineer", "Kỹ Sư UFO" }, { "Alien Scientist", "Nhà Khoa Học Alien" }, { "Base Commander", "Chỉ Huy Căn Cứ" },
            { "Atlantis Conqueror", "Kẻ Chinh Phục Atlantis" },
            { "First Contact", "Tiếp Xúc Đầu Tiên" }, { "Farm Guardian", "Hộ Vệ Nông Trại" }, { "Tropical Defender", "Phòng Thủ Nhiệt Đới" },
            { "City Protector", "Bảo Vệ Thành Phố" }, { "Atlantis Guardian", "Hộ Vệ Atlantis" },
        };

        private static readonly Dictionary<string, string> DescVi = new Dictionary<string, string>
        {
            { "Defeat {0} zombies", "Tiêu diệt {0} zombie" }, { "Absorb {0} Energy with the beam", "Hút {0} Năng lượng bằng tia kéo" },
            { "Build {0} towers in battle", "Xây {0} tháp trong trận" }, { "Upgrade towers {0} times in battle", "Nâng cấp tháp {0} lần trong trận" },
            { "Win {0} campaign level", "Thắng {0} level chiến dịch" }, { "Defeat {0} boss or mini boss", "Hạ {0} trùm hoặc trùm nhỏ" },
            { "Win a level with {1}%+ base HP", "Thắng một level với căn cứ còn {1}%+ HP" }, { "Complete {0} other daily missions", "Hoàn thành {0} nhiệm vụ ngày khác" },
            { "Defeat {0} zombies this week", "Tiêu diệt {0} zombie trong tuần" }, { "Build {0} towers this week", "Xây {0} tháp trong tuần" },
            { "Upgrade towers {0} times this week", "Nâng cấp tháp {0} lần trong tuần" }, { "Win {0} campaign levels this week", "Thắng {0} level chiến dịch trong tuần" },
            { "Defeat {0} bosses or mini bosses", "Hạ {0} trùm hoặc trùm nhỏ" }, { "Win {0} levels with the base untouched", "Thắng {0} level mà căn cứ không mất máu" },
            { "Absorb {0} Energy this week", "Hút {0} Năng lượng trong tuần" }, { "Complete {0} research levels", "Hoàn thành {0} cấp nghiên cứu" },
            { "Win your first battle", "Thắng trận đầu tiên" }, { "Absorb {0} Energy", "Hút {0} Năng lượng" },
            { "Upgrade or craft UFO equipment {0} times", "Nâng cấp hoặc chế tạo trang bị UFO {0} lần" }, { "Complete {0} base constructions", "Hoàn thành {0} công trình căn cứ" },
            { "Win Level 5 - The Lost Atlantis", "Thắng Level 5 - Atlantis Thất Lạc" },
        };

        private static int AddMissionTexts(System.Action<string, string, string> add)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<MissionCatalog>(GalacticDataSetup.MissionsPath);
            if (catalog == null) return 0;
            int n = 0;
            foreach (MissionDefinition d in catalog.Missions)
            {
                if (d == null || string.IsNullOrEmpty(d.Id)) continue;
                n++;
                add("mission." + d.Id + ".title", d.Title, ViTitle(d.Title));
                add("mission." + d.Id + ".desc", d.Description, ViDesc(d.Description));
            }

            return n;
        }

        private static string ViTitle(string en)
        {
            if (string.IsNullOrEmpty(en)) return en;
            if (TitleVi.TryGetValue(en, out string vi)) return vi;
            int sep = en.IndexOf(": ", System.StringComparison.Ordinal);
            if (sep > 0)
            {
                string head = en.Substring(0, sep), tail = en.Substring(sep + 2);
                string tailVi = tail == "Boss Defeated" ? "Hạ Trùm" : tail == "Tower Strategy" ? "Chiến Thuật Tháp" : tail == "Perfect Clear" ? "Hoàn Hảo" : tail;
                return (TitleVi.TryGetValue(head, out string headVi) ? headVi : head) + ": " + tailVi;
            }

            return en;
        }

        private static string ViDesc(string en)
        {
            if (string.IsNullOrEmpty(en)) return en;
            if (DescVi.TryGetValue(en, out string vi)) return vi;
            // campaign: "Level N: ..."
            int sep = en.IndexOf(": ", System.StringComparison.Ordinal);
            if (en.StartsWith("Level ") && sep > 0)
            {
                string head = en.Substring(0, sep), tail = en.Substring(sep + 2);
                string tailVi = tail switch
                {
                    "defend the Alien Base and win" => "bảo vệ Căn cứ Alien và chiến thắng",
                    "defeat the final boss in a winning run" => "hạ trùm cuối trong một trận thắng",
                    "win after {1}+ tower upgrades in one run" => "thắng sau {1}+ lần nâng cấp tháp trong một trận",
                    "win with the base untouched" => "thắng mà căn cứ không mất máu",
                    _ => tail,
                };
                return head + ": " + tailVi;
            }

            return en;
        }
    }
}
