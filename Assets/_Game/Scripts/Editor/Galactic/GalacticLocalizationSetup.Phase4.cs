using AlienDefense.LiveOps;
using UnityEditor;

namespace AlienDefense.EditorTools.Galactic
{
    /// <summary>Phase 4 texts: Event Center, event detail, mode HUD / result, Boss Hunt telegraphs, onboarding steps, Missions EVENT
    /// tab, and every GameModeDefinition title / description / rule / objective key (read from the assets, English; Vietnamese is
    /// authored for the fixed UI strings and stays unshipped like the rest of the table).</summary>
    public static partial class GalacticLocalizationSetup
    {
        private static void AddPhase4Texts(System.Action<string, string, string> A)
        {
            A("menu.rail.events", "Events", "Sự kiện");
            A("events.title", "EVENT CENTER", "TRUNG TÂM SỰ KIỆN");
            A("events.featured", "FEATURED", "NỔI BẬT");
            A("events.retry", "RETRY", "THỬ LẠI");
            A("events.loading", "Loading events...", "Đang tải sự kiện...");
            A("events.offline", "Events need a connection. Check your network and try again.", "Sự kiện cần kết nối mạng. Kiểm tra mạng rồi thử lại.");
            A("events.none", "No events right now - check back soon!", "Hiện chưa có sự kiện - quay lại sau nhé!");
            A("events.locked", "Complete more campaign levels to unlock the Event Center.", "Hoàn thành thêm màn chiến dịch để mở Trung tâm Sự kiện.");
            A("events.update_required", "A new version is required to enter events. Please update the game.", "Cần bản mới để vào sự kiện. Hãy cập nhật game.");
            A("events.section.daily", "DAILY CHALLENGES", "THỬ THÁCH HẰNG NGÀY");
            A("events.section.weekly", "WEEKLY EVENTS", "SỰ KIỆN TUẦN");
            A("events.section.special", "SPECIAL EVENTS", "SỰ KIỆN ĐẶC BIỆT");
            A("events.section.upcoming", "UPCOMING", "SẮP DIỄN RA");
            A("events.rules", "RULES", "LUẬT CHƠI");
            A("events.rewards", "REWARDS", "PHẦN THƯỞNG");
            A("events.start", "START", "BẮT ĐẦU");
            A("events.claim", "CLAIM MILESTONES", "NHẬN MỐC THƯỞNG");
            A("events.starting", "Preparing the battle...", "Đang chuẩn bị trận đấu...");
            A("events.claiming", "Claiming...", "Đang nhận...");
            A("events.claim_closed", "The claim window has closed.", "Đã hết thời gian nhận thưởng.");
            A("events.claim_failed", "Could not claim right now - try again.", "Chưa nhận được - hãy thử lại.");
            A("events.maintenance_short", "MAINTENANCE", "BẢO TRÌ");
            A("events.update_short", "UPDATE REQUIRED", "CẦN CẬP NHẬT");
            A("events.entry_closed", "ENTRY CLOSED", "HẾT LƯỢT VÀO");
            A("events.no_tries", "NO TRIES LEFT TODAY", "HẾT LƯỢT HÔM NAY");
            A("events.no_energy", "NOT ENOUGH ENERGY", "KHÔNG ĐỦ NĂNG LƯỢNG");
            A("events.no_energy_long", "Not enough energy for this battle.", "Không đủ năng lượng cho trận này.");
            A("events.err.no_attempts", "No tries left today. Come back after the daily reset.", "Hết lượt hôm nay. Quay lại sau khi làm mới.");
            A("events.err.entry_closed", "This event no longer accepts new battles.", "Sự kiện không nhận trận mới nữa.");
            A("events.err.not_started", "This event has not started yet.", "Sự kiện chưa bắt đầu.");
            A("events.err.requirements", "Complete more campaign levels to enter.", "Hoàn thành thêm màn chiến dịch để tham gia.");
            A("events.err.update", "Please update the game to enter events.", "Hãy cập nhật game để vào sự kiện.");
            A("events.err.maintenance", "Events are under maintenance. Please try again later.", "Sự kiện đang bảo trì. Vui lòng thử lại sau.");
            A("events.err.rate", "Too many requests - wait a moment.", "Quá nhiều yêu cầu - đợi một chút.");
            A("events.err.generic", "Could not start the battle. Check your connection and try again.", "Không bắt đầu được trận. Kiểm tra kết nối rồi thử lại.");
            A("events.diff.normal", "NORMAL", "THƯỜNG");
            A("events.diff.hard", "HARD", "KHÓ");
            A("events.diff.nightmare", "NIGHTMARE", "ÁC MỘNG");
            A("mode.result.score", "SCORE", "ĐIỂM");
            A("mode.result.continue", "CONTINUE", "TIẾP TỤC");
            A("missions.tab.event", "EVENT", "SỰ KIỆN");
            A("missions.event_locked", "Open the Event Center to start this week's event missions.", "Mở Trung tâm Sự kiện để bắt đầu nhiệm vụ sự kiện tuần này.");
            A("missions.event_ends", "Event ends in {0}", "Sự kiện kết thúc sau {0}");
            A("ob.ok", "GOT IT", "ĐÃ HIỂU");
            A("ob.skip", "SKIP TUTORIAL", "BỎ QUA HƯỚNG DẪN");
            foreach (OnboardingStep s in OnboardingService.DefaultSteps())
            {
                A(s.TitleKey, s.Title, string.Empty);
                A(s.BodyKey, s.Body, string.Empty);
            }

            A("bosshunt.phase1", "PHASE 1", "GIAI ĐOẠN 1");
            A("bosshunt.phase2", "PHASE 2 - SHIELDED", "GIAI ĐOẠN 2 - CÓ KHIÊN");
            A("bosshunt.phase3", "PHASE 3 - ENRAGED", "GIAI ĐOẠN 3 - NỔI ĐIÊN");
            A("bosshunt.tg.summon", "MINIONS INCOMING!", "ĐỆ TỬ XUẤT HIỆN!");
            A("bosshunt.tg.strike", "BASE STRIKE CHARGING - CLEAR THE MINIONS!", "BOSS SẮP ĐÁNH CĂN CỨ - DIỆT ĐỆ TỬ NGAY!");
            A("bosshunt.tg.shield", "BOSS SHIELD UP!", "BOSS BẬT KHIÊN!");
            A("bosshunt.tg.enrage", "THE BOSS IS ENRAGED!", "BOSS NỔI ĐIÊN!");

            var catalog = AssetDatabase.LoadAssetAtPath<GameModeCatalog>("Assets/_Game/Data/LiveOps/GameModeCatalog.asset");
            if (catalog == null) return;
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (GameModeDefinition m in catalog.Modes)
            {
                if (m == null) continue;
                if (!string.IsNullOrEmpty(m.TitleKey)) A(m.TitleKey, m.Title, string.Empty);
                if (!string.IsNullOrEmpty(m.DescriptionKey)) A(m.DescriptionKey, m.Description, string.Empty);
                for (int i = 0; i < m.Rules.Length && i < m.RuleKeys.Length; i++) A(m.RuleKeys[i], m.Rules[i], string.Empty);
                foreach (CosmicObjective o in m.Objectives) if (!string.IsNullOrEmpty(o.LabelKey) && seen.Add(o.LabelKey)) A(o.LabelKey, o.Label, string.Empty);
                if (m.BossHunt != null && !string.IsNullOrEmpty(m.BossHunt.TitleKey) && seen.Add(m.BossHunt.TitleKey)) A(m.BossHunt.TitleKey, m.BossHunt.Title, string.Empty);
            }
        }
    }
}
