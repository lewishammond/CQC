using System;
using UnityEngine;
using Unity.Steamworks.Interop;

namespace CQC.Steam.Accounts
{
    /// <summary>Convenient access to the signed-in Steam user, their friends, and their avatar images.</summary>
    public static class CurrentUser
    {
        /// <summary>The signed-in user's Steam account ID.</summary>
        public static SteamAccountId Id => SteamAccountId.FromNative(SteamUser.GetSteamID());

        /// <summary>The signed-in user's current Steam persona name.</summary>
        public static string Name => SteamFriends.GetPersonaName();

        /// <summary>
        /// Returns immediate Steam friends as strongly typed IDs. Pass any returned value directly
        /// to <c>SteamRemotePlayTogether.Invite</c>.
        /// </summary>
        public static SteamAccountId[] GetFriends()
        {
            const EFriendFlags flags = EFriendFlags.k_EFriendFlagImmediate;
            int count = SteamFriends.GetFriendCount(flags);
            var friends = new SteamAccountId[count];

            for (int index = 0; index < count; index++)
                friends[index] = SteamAccountId.FromNative(SteamFriends.GetFriendByIndex(index, flags));

            return friends;
        }

        /// <summary>Gets Steam's currently cached persona name for an account.</summary>
        public static string GetName(SteamAccountId account)
        {
            return SteamFriends.GetFriendPersonaName(account.ToNative());
        }

        /// <summary>
        /// Attempts to create a Unity texture from a Steam profile picture. Returns <c>false</c>
        /// while Steam is still loading the avatar or when the account has none. The returned
        /// texture belongs to the caller and should be destroyed when it is no longer needed.
        /// </summary>
        public static bool TryGetProfilePicture(
            SteamAccountId account,
            SteamProfilePictureSize size,
            out Texture2D texture)
        {
            texture = null;
            int imageHandle = GetImageHandle(account, size);
            if (imageHandle <= 0 || !SteamUtils.GetImageSize(imageHandle, out uint width, out uint height))
                return false;

            long byteCount = (long)width * height * 4;
            if (byteCount > int.MaxValue)
                return false;

            var pixels = new byte[(int)byteCount];
            if (!SteamUtils.GetImageRGBA(imageHandle, pixels, pixels.Length))
                return false;

            FlipVertically(pixels, (int)width, (int)height);
            texture = new Texture2D((int)width, (int)height, TextureFormat.RGBA32, false);
            texture.LoadRawTextureData(pixels);
            texture.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return true;
        }

        /// <summary>Returns the raw Steam image handle, or a negative value while it is loading.</summary>
        public static int GetProfilePictureHandle(SteamAccountId account, SteamProfilePictureSize size)
        {
            return GetImageHandle(account, size);
        }

        static int GetImageHandle(SteamAccountId account, SteamProfilePictureSize size)
        {
            CSteamID nativeAccount = account.ToNative();
            switch (size)
            {
                case SteamProfilePictureSize.Small: return SteamFriends.GetSmallFriendAvatar(nativeAccount);
                case SteamProfilePictureSize.Medium: return SteamFriends.GetMediumFriendAvatar(nativeAccount);
                default: return SteamFriends.GetLargeFriendAvatar(nativeAccount);
            }
        }

        // Steam's RGBA rows begin at the top; Texture2D.LoadRawTextureData expects the bottom row first.
        static void FlipVertically(byte[] pixels, int width, int height)
        {
            int rowBytes = width * 4;
            for (int topRow = 0, bottomRow = height - 1; topRow < bottomRow; topRow++, bottomRow--)
            {
                int topOffset = topRow * rowBytes;
                int bottomOffset = bottomRow * rowBytes;
                for (int column = 0; column < rowBytes; column++)
                {
                    byte pixel = pixels[topOffset + column];
                    pixels[topOffset + column] = pixels[bottomOffset + column];
                    pixels[bottomOffset + column] = pixel;
                }
            }
        }
    }

    public enum SteamProfilePictureSize
    {
        Small,
        Medium,
        Large
    }
}
