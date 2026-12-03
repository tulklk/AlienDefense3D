using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.Mail
{
    public enum MailDefinitionStatus
    {
        Draft = 0,
        Scheduled = 1,
        Published = 2,
        Cancelled = 3,
    }

    /// <summary>A mail authored in the Editor (Galactic Mail Center window). Bundled catalog mail is delivered locally to
    /// every account once Published and its delivery time has passed; server mail (galactic_mail.js) uses the same fields.
    /// Content and attachments of a Published definition are frozen by the admin tool (a change needs a new MailId), so a
    /// claim can never be re-paid under a changed payload.</summary>
    [CreateAssetMenu(menuName = "AlienDefense/Mail/Mail Definition", fileName = "Mail_")]
    public sealed class MailDefinition : ScriptableObject
    {
        [SerializeField, Tooltip("Stable id (letters, digits, '_' and '-'). Never reuse an id for different content.")]
        private string _mailId = "mail_";

        [SerializeField]
        private string _templateId;

        [SerializeField]
        private MailCategory _category = MailCategory.DeveloperUpdate;

        [SerializeField]
        private MailDefinitionStatus _status = MailDefinitionStatus.Draft;

        [SerializeField, Tooltip("Development sample: shown only in the Editor / development builds and paid by a MOCK economy.")]
        private bool _devSample;

        [SerializeField]
        private string _sender = "Galactic Command";

        [SerializeField]
        private string _subject = "New transmission";

        [SerializeField]
        private string _previewText;

        [SerializeField, TextArea(6, 30), Tooltip("TextMeshPro rich text; only safe tags survive (MailContentSanitizer).")]
        private string _body;

        [SerializeField, Tooltip("Banner art id (MailArtCatalog). Empty = the category banner.")]
        private string _bannerId;

        [SerializeField]
        private int _priority;

        [SerializeField]
        private bool _pinned;

        [SerializeField, Tooltip("UTC, ISO 8601 (2026-12-01T00:00:00Z). Empty = immediately.")]
        private string _deliverAtUtc;

        [SerializeField, Tooltip("UTC, ISO 8601. Empty = never expires. No default policy: the owner decides per mail.")]
        private string _expiresAtUtc;

        [SerializeField]
        private string _sourceType;

        [SerializeField]
        private string _sourceId;

        [SerializeField]
        private List<MailAttachment> _attachments = new List<MailAttachment>();

        public string MailId => _mailId;
        public MailCategory Category => _category;
        public MailDefinitionStatus Status => _status;
        public bool IsDevSample => _devSample;
        public string Subject => _subject;
        public IReadOnlyList<MailAttachment> Attachments => _attachments;
        public string DeliverAtUtcText => _deliverAtUtc;
        public string ExpiresAtUtcText => _expiresAtUtc;

        public static bool TryParseUtc(string text, out long ticks)
        {
            ticks = 0;
            if (string.IsNullOrWhiteSpace(text))
            {
                return true;
            }

            if (DateTime.TryParse(text, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out DateTime utc))
            {
                ticks = utc.Ticks;
                return true;
            }

            return false;
        }

        public MailMessage ToMessage()
        {
            TryParseUtc(_deliverAtUtc, out long deliver);
            TryParseUtc(_expiresAtUtc, out long expires);
            return new MailMessage
            {
                MailId = _mailId,
                TemplateId = _templateId,
                Category = _category,
                Origin = _devSample ? MailOrigin.DevSample : MailOrigin.Catalog,
                SenderDisplayName = _sender,
                Subject = _subject,
                PreviewText = _previewText,
                Body = _body,
                BannerId = _bannerId,
                Priority = _priority,
                Pinned = _pinned,
                CreatedAtUtcTicks = deliver,
                DeliverAtUtcTicks = deliver,
                ExpiresAtUtcTicks = expires,
                SourceType = _sourceType,
                SourceId = _sourceId,
                Attachments = new List<MailAttachment>(_attachments ?? new List<MailAttachment>()),
            };
        }
    }
}
