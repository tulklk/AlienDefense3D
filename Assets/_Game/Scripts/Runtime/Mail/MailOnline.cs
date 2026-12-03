using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Online.Social;
using UnityEngine;

namespace AlienDefense.Mail
{
    // Wire classes of galactic_mail.js (JsonUtility: field names match the script; every field is always present).

    [Serializable]
    public sealed class MailAttachmentDto
    {
        /// <summary>0 coins, 1 gems, 2 xp, 3 item (MailAttachmentType).</summary>
        public int t;
        public string id;
        public int n;
    }

    [Serializable]
    public sealed class MailDto
    {
        public string id;
        public int cat;
        public string sender;
        public string subject;
        public string preview;
        public string body;
        public string banner;
        public int prio;
        public bool pinned;
        public long deliverAt;
        public long expiresAt;
        public string srcType;
        public string srcId;
        public List<MailAttachmentDto> att = new List<MailAttachmentDto>();
    }

    [Serializable]
    public sealed class MailStateDto
    {
        public string id;
        public long read;
        /// <summary>0 none, 2 claimed (the server never reports "pending": a claim is one atomic write there).</summary>
        public int claim;
        public long deleted;
        public string tx;
    }

    /// <summary>v4: the part of a grant the SERVER already paid into the authoritative wallet (migrated accounts).</summary>
    [Serializable]
    public sealed class MailWalletDto
    {
        public int gems;
        public int after;
        public int rev;
    }

    [Serializable]
    public sealed class MailGrantDto
    {
        public string tx;
        public string mailId;
        public long at;
        public List<MailAttachmentDto> att = new List<MailAttachmentDto>();
        public MailWalletDto wallet; // null / gems 0 = nothing paid server-side (device grant only)
    }

    [Serializable]
    public sealed class MailInboxDataDto
    {
        public long serverNow;
        public List<MailDto> mails = new List<MailDto>();
        public List<MailStateDto> states = new List<MailStateDto>();
        public List<MailGrantDto> pending = new List<MailGrantDto>();
        /// <summary>Acknowledged grants bound to THIS device (v3): re-applied only when the device's save lost them.</summary>
        public List<MailGrantDto> settled = new List<MailGrantDto>();
    }

    [Serializable]
    public sealed class MailClaimDataDto
    {
        public bool hasGrant;
        public MailGrantDto grant;
        public long serverNow;
    }

    [Serializable]
    public sealed class MailCountDataDto
    {
        public int count;
    }

    [Serializable] internal sealed class MailIdsRequest { public List<string> ids = new List<string>(); }
    [Serializable] internal sealed class MailIdRequest { public string mailId; public string device; }
    [Serializable] internal sealed class MailInboxRequest { public string device; }
    [Serializable] internal sealed class MailAckRequest { public List<string> txIds = new List<string>(); }

    public sealed class MailBackendException : Exception
    {
        public readonly string Reason;
        public readonly bool Transient;

        public MailBackendException(string reason, bool transient) : base(reason)
        {
            Reason = reason;
            Transient = transient;
        }
    }

    /// <summary>Server side of the mailbox (galactic_mail.js). The player never sends amounts or another player's id.</summary>
    public interface IOnlineMailBackend
    {
        Task<MailInboxDataDto> FetchAsync();
        Task<MailClaimDataDto> ClaimAsync(string mailId);
        Task MarkReadAsync(IReadOnlyList<string> mailIds);
        Task<int> DeleteAsync(IReadOnlyList<string> mailIds);
        Task AckAsync(IReadOnlyList<string> transactionIds);
    }

    /// <summary>galactic_mail.js through the shared Cloud Code seam ({action, payloadJson} -> {status, reason, dataJson}).
    /// Constructed only where MailCatalog enables online mail for the environment (none yet: the module is not deployed).</summary>
    public sealed class GalacticMailBackend : IOnlineMailBackend
    {
        public const string Endpoint = "galactic_mail";
        private readonly ISocialBackend _backend;
        private readonly Func<string> _deviceId;
        private readonly Func<bool> _ready;

        /// <param name="deviceId">Opaque device key (the season rewards' one by default): a claim is bound to the device
        /// that made it, so only that device finishes or re-applies the grant.</param>
        /// <param name="ready">True only while the signed-in session runs in the environment mail was enabled for; while it is
        /// false every call fails as a transient "offline" (nothing is sent).</param>
        public GalacticMailBackend(ISocialBackend backend, Func<string> deviceId = null, Func<bool> ready = null)
        {
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
            _deviceId = deviceId ?? AlienDefense.Online.Leaderboards.SeasonRewardsService.DeviceKey;
            _ready = ready;
        }

        public Task<MailInboxDataDto> FetchAsync() =>
            Call<MailInboxDataDto>("inbox", JsonUtility.ToJson(new MailInboxRequest { device = _deviceId() }));

        public Task<MailClaimDataDto> ClaimAsync(string mailId) =>
            Call<MailClaimDataDto>("claim", JsonUtility.ToJson(new MailIdRequest { mailId = mailId, device = _deviceId() }));

        public async Task MarkReadAsync(IReadOnlyList<string> mailIds)
        {
            var r = new MailIdsRequest();
            r.ids.AddRange(mailIds);
            await Call<MailCountDataDto>("read", JsonUtility.ToJson(r));
        }

        public async Task<int> DeleteAsync(IReadOnlyList<string> mailIds)
        {
            var r = new MailIdsRequest();
            r.ids.AddRange(mailIds);
            MailCountDataDto d = await Call<MailCountDataDto>("delete", JsonUtility.ToJson(r));
            return d != null ? d.count : 0;
        }

        public async Task AckAsync(IReadOnlyList<string> transactionIds)
        {
            var r = new MailAckRequest();
            r.txIds.AddRange(transactionIds);
            await Call<MailCountDataDto>("ack", JsonUtility.ToJson(r));
        }

        private async Task<T> Call<T>(string action, string payload) where T : class
        {
            if (_ready != null && !_ready()) throw new MailBackendException("not_signed_in_to_mail_environment", true);
            SocialAnswer answer;
            try
            {
                answer = await _backend.CallAsync(action, payload);
            }
            catch (Exception e)
            {
                throw new MailBackendException("service_unavailable: " + e.GetType().Name, true);
            }

            if (answer == null)
            {
                throw new MailBackendException("no_answer", true);
            }

            if (answer.status == "ok")
            {
                return string.IsNullOrEmpty(answer.dataJson) ? null : JsonUtility.FromJson<T>(answer.dataJson);
            }

            bool transient = answer.status == "error" || answer.reason == "rate_limited" || answer.reason == "conflict";
            throw new MailBackendException(string.IsNullOrEmpty(answer.reason) ? answer.status : answer.reason, transient);
        }

        public static MailMessage ToMessage(MailDto d)
        {
            var m = new MailMessage
            {
                MailId = d.id,
                Category = Enum.IsDefined(typeof(MailCategory), d.cat) ? (MailCategory)d.cat : MailCategory.System,
                Origin = MailOrigin.Server,
                SenderDisplayName = d.sender,
                Subject = d.subject,
                PreviewText = d.preview,
                Body = d.body,
                BannerId = d.banner,
                Priority = d.prio,
                Pinned = d.pinned,
                CreatedAtUtcTicks = d.deliverAt > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(d.deliverAt).UtcTicks : 0,
                DeliverAtUtcTicks = d.deliverAt > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(d.deliverAt).UtcTicks : 0,
                ExpiresAtUtcTicks = d.expiresAt > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(d.expiresAt).UtcTicks : 0,
                SourceType = d.srcType,
                SourceId = d.srcId,
            };
            if (d.att != null)
            {
                foreach (MailAttachmentDto a in d.att)
                {
                    m.Attachments.Add(ToAttachment(a));
                }
            }

            return m;
        }

        public static MailAttachment ToAttachment(MailAttachmentDto a) =>
            new MailAttachment((MailAttachmentType)a.t, a.n, a.id); // an unknown type stays unknown: the validator refuses it
    }
}
