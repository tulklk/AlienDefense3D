using System;
using System.Collections.Generic;
using AlienDefense.LiveOps;

namespace AlienDefense.Mail
{
    /// <summary>One producer of mail. Sources only describe content; per-player state is MailService's job.</summary>
    public interface IMailSource
    {
        void Collect(DateTime utcNow, List<MailMessage> into);
    }

    /// <summary>Bundled mail from MailCatalog: Published (or Scheduled whose time came) definitions, delivered locally.
    /// Development samples are included only when asked (Editor / development builds).</summary>
    public sealed class CatalogMailSource : IMailSource
    {
        private readonly MailCatalog _catalog;
        private readonly bool _includeDevSamples;

        public CatalogMailSource(MailCatalog catalog, bool includeDevSamples)
        {
            _catalog = catalog;
            _includeDevSamples = includeDevSamples;
        }

        public void Collect(DateTime utcNow, List<MailMessage> into)
        {
            if (_catalog == null)
            {
                return;
            }

            foreach (MailDefinition d in _catalog.Mails)
            {
                if (d == null || string.IsNullOrWhiteSpace(d.MailId))
                {
                    continue;
                }

                if (d.IsDevSample && !_includeDevSamples)
                {
                    continue;
                }

                bool live = d.Status == MailDefinitionStatus.Published || d.Status == MailDefinitionStatus.Scheduled;
                if (!live && !d.IsDevSample)
                {
                    continue; // drafts and cancelled mail never reach players
                }

                MailMessage m = d.ToMessage();
                if (m.IsDeliveredAt(utcNow))
                {
                    into.Add(m);
                }
            }
        }
    }

    /// <summary>LiveOps announcements (galactic_events config, server-validated) shown as read-only Developer Update mail.
    /// They never carry rewards. Times arrive as Unix milliseconds.</summary>
    public sealed class LiveOpsAnnouncementMailSource : IMailSource
    {
        private readonly LiveOpsConfigService _config;
        private readonly List<AnnouncementDto> _scratch = new List<AnnouncementDto>();

        public LiveOpsAnnouncementMailSource(LiveOpsConfigService config)
        {
            _config = config;
        }

        public void Collect(DateTime utcNow, List<MailMessage> into)
        {
            if (_config == null)
            {
                return;
            }

            _scratch.Clear();
            _config.GetAnnouncements(utcNow, _scratch);
            foreach (AnnouncementDto a in _scratch)
            {
                if (a == null || string.IsNullOrWhiteSpace(a.id))
                {
                    continue;
                }

                long start = a.startsAt > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(a.startsAt).UtcTicks : 0;
                into.Add(new MailMessage
                {
                    MailId = "ann_" + a.id,
                    Category = MailCategory.DeveloperUpdate,
                    Origin = MailOrigin.LiveOpsAnnouncement,
                    SenderDisplayName = "Galactic Command",
                    Subject = a.title,
                    PreviewText = a.body,
                    Body = a.body,
                    Priority = a.priority,
                    CreatedAtUtcTicks = start,
                    DeliverAtUtcTicks = start,
                    ExpiresAtUtcTicks = a.endsAt > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(a.endsAt).UtcTicks : 0,
                    SourceType = "liveops_announcement",
                    SourceId = a.id,
                });
            }
        }
    }
}
