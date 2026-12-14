using JobExperienceWorld.Network;
using JobExperienceWorld.World;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace JobExperienceWorld.Server
{
    /// <summary>
    /// 운영자 → 기기 메시지 (NGO named message, 씬 NetworkObject 없이): 공지, 광장으로·경기장으로 보내기.
    /// 강제 퇴장은 메시지 대신 연결 끊기 사유(KickReason)로 알린다 (끊기 직전 메시지는 유실될 수 있음).
    /// </summary>
    public static class ServerMessages
    {
        public const string Announce = "JE.Announce";
        public const string ToPlaza = "JE.ToPlaza";
        public const string ToArena = "JE.ToArena"; // 예전 이름 (지금은 ToZone(Arena)를 보낸다, 받는 쪽은 그대로 둔다)
        public const string ToZone = "JE.ToZone";   // byte = ZoneKind (지시서 024)
        public const string KickReason = "운영자가 연결을 끊었어요";
        public const int MaxAnnouncementLength = 60;
        public const float AnnouncementSeconds = 6f;

        // ───────── 서버 ─────────

        public static void SendAnnouncement(string text)
        {
            var manager = NetworkManager.Singleton;
            text = text?.Trim() ?? "";
            if (manager == null || !manager.IsServer || text.Length == 0)
            {
                return;
            }

            if (text.Length > MaxAnnouncementLength)
            {
                text = text.Substring(0, MaxAnnouncementLength);
            }

            using (var writer = new FastBufferWriter(FastBufferWriter.GetWriteSize(text), Allocator.Temp))
            {
                writer.WriteValueSafe(text);
                manager.CustomMessagingManager.SendNamedMessageToAll(Announce, writer, NetworkDelivery.Reliable);
            }

            Debug.Log($"[ServerMessages] 공지: {text}");
        }

        public static void SendToPlaza(ulong clientId) => SendMove(ToPlaza, clientId, "광장으로");

        /// <summary>경기장 방 입구 홀로 보낸다 (이미 경기장 방에 있는지는 부르는 쪽이 거른다).</summary>
        public static void SendToArena(ulong clientId) => SendToZone(clientId, ZoneKind.Arena);

        /// <summary>그 구역 입구로 보낸다 (광장 = 스폰 지점).</summary>
        public static void SendToZone(ulong clientId, ZoneKind kind) => SendMove(ToZone, clientId, $"{WorldZones.Label(kind)}(으)로", (byte)kind);

        private static void SendMove(string message, ulong clientId, string label, byte value = 0)
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer)
            {
                return;
            }

            using (var writer = new FastBufferWriter(1, Allocator.Temp))
            {
                writer.WriteByteSafe(value);
                manager.CustomMessagingManager.SendNamedMessage(message, clientId, writer, NetworkDelivery.Reliable);
            }

            Debug.Log($"[ServerMessages] 클라이언트 {clientId} {label} 보냄");
        }

        public static void Kick(ulong clientId)
        {
            var manager = NetworkManager.Singleton;
            if (manager != null && manager.IsServer && clientId != NetworkManager.ServerClientId)
            {
                manager.DisconnectClient(clientId, KickReason);
                Debug.Log($"[ServerMessages] 클라이언트 {clientId} 강제 퇴장");
            }
        }

        // ───────── 클라이언트 (NetworkBootstrap이 접속할 때마다 등록) ─────────

        public static void RegisterClientHandlers(NetworkManager manager)
        {
            var messaging = manager.CustomMessagingManager;
            if (messaging == null)
            {
                return;
            }

            messaging.RegisterNamedMessageHandler(Announce, (sender, reader) =>
            {
                if (sender != NetworkManager.ServerClientId)
                {
                    return;
                }

                reader.ReadValueSafe(out string text);
                AnnouncementDisplay.Show(text, AnnouncementSeconds);
            });

            messaging.RegisterNamedMessageHandler(ToPlaza, (sender, _) =>
            {
                if (sender == NetworkManager.ServerClientId && NetworkPlayer.Local != null)
                {
                    NetworkPlayer.Local.MoveRigToSpawnPoint();
                    AnnouncementDisplay.Show("운영자가 광장으로 옮겨 줬어요", 3f);
                }
            });

            messaging.RegisterNamedMessageHandler(ToArena, (sender, _) =>
            {
                var local = NetworkPlayer.Local;
                if (sender != NetworkManager.ServerClientId || local == null)
                {
                    return;
                }

                if (local.TryGetComponent<JobExperienceWorld.Paint.PaintPlayerState>(out var paint) && paint.IsDown)
                {
                    return; // 다운 중엔 관전석 → 부활 흐름을 깨지 않는다
                }

                local.MoveRigToZone(ZoneKind.Arena);
                AnnouncementDisplay.Show("운영자가 경기장으로 옮겨 줬어요", 3f);
            });

            messaging.RegisterNamedMessageHandler(ToZone, (sender, reader) =>
            {
                var local = NetworkPlayer.Local;
                if (sender != NetworkManager.ServerClientId || local == null)
                {
                    return;
                }

                reader.ReadByteSafe(out var value);
                var kind = (ZoneKind)value;
                if (local.TryGetComponent<JobExperienceWorld.Paint.PaintPlayerState>(out var paint) && paint.IsDown)
                {
                    return; // 다운 중엔 관전석 → 부활 흐름을 깨지 않는다
                }

                local.MoveRigToZone(kind);
                AnnouncementDisplay.Show($"운영자가 {WorldZones.Label(kind)}(으)로 옮겨 줬어요", 3f);
            });
        }

        public static void UnregisterClientHandlers(NetworkManager manager)
        {
            var messaging = manager != null ? manager.CustomMessagingManager : null;
            if (messaging != null)
            {
                messaging.UnregisterNamedMessageHandler(Announce);
                messaging.UnregisterNamedMessageHandler(ToPlaza);
                messaging.UnregisterNamedMessageHandler(ToArena);
                messaging.UnregisterNamedMessageHandler(ToZone);
            }
        }
    }
}
