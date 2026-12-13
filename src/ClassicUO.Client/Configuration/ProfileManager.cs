// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.IO;
using ClassicUO.Game.Managers;
using ClassicUO.Utility;
using Microsoft.Xna.Framework;

namespace ClassicUO.Configuration
{
    internal static class ProfileManager
    {
        public static GlobalProfile GlobalProfile { get; private set; }
        public static Profile CurrentProfile { get; private set; }
        public static string ProfilePath { get; private set; }

        private static string _rootPath;
        private static string RootPath
        {
            get
            {
                if (string.IsNullOrEmpty(_rootPath))
                {
                    if (string.IsNullOrWhiteSpace(Settings.GlobalSettings.ProfilesPath))
                    {
                        _rootPath = Path.Combine(CUOEnviroment.ExecutablePath, "Data", "Profiles");
                    }
                    else
                    {
                        _rootPath = Settings.GlobalSettings.ProfilesPath;
                    }
                }

                return _rootPath;
            }
        }

        public static void Load(string servername, string username, string charactername)
        {
            GlobalProfile = ConfigurationResolver.Load<GlobalProfile>(Path.Combine(RootPath, "globalprofile.json"), ProfileJsonContext.DefaultToUse.GlobalProfile) ?? new GlobalProfile();

            string fileToLoad = GetProfileFilePath(username, servername, charactername);

            ProfilePath = FileSystemHelper.CreateFolderIfNotExists(GetProfilePath(username, servername, charactername));
            CurrentProfile = ConfigurationResolver.Load<Profile>(fileToLoad, ProfileJsonContext.DefaultToUse.Profile) ?? NewFromDefault();

            CurrentProfile.Username = username;
            CurrentProfile.ServerName = servername;
            CurrentProfile.CharacterName = charactername;

            ValidateFields(CurrentProfile);
        }

        public static void SetProfileAsDefault(Profile profile)
        {
            Save(profile, RootPath, "default.json");
        }

        public static Profile NewFromDefault()
        {
            return ConfigurationResolver.Load<Profile>(Path.Combine(RootPath, "default.json"), ProfileJsonContext.DefaultToUse.Profile) ?? new Profile();
        }

        private static void ValidateFields(Profile profile)
        {
            if (profile == null)
            {
                return;
            }

            if (string.IsNullOrEmpty(profile.ServerName))
            {
                throw new InvalidDataException();
            }

            if (string.IsNullOrEmpty(profile.Username))
            {
                throw new InvalidDataException();
            }

            if (string.IsNullOrEmpty(profile.CharacterName))
            {
                throw new InvalidDataException();
            }

            if (profile.WindowClientBounds.X < 600)
            {
                profile.WindowClientBounds = new Point(600, profile.WindowClientBounds.Y);
            }

            if (profile.WindowClientBounds.Y < 480)
            {
                profile.WindowClientBounds = new Point(profile.WindowClientBounds.X, 480);
            }
        }

        public static void UnLoadProfile()
        {
            GlobalProfile = null;
            CurrentProfile = null;
        }

        /// <summary>
        ///     Reads the WindowBorderless preference from the last used profile file
        ///     without loading it as the current profile: the login scene needs the
        ///     window preference before any profile is loaded (profiles load only
        ///     when entering the world).
        /// </summary>
        public static bool TryGetLastProfileWindowBorderless()
        {
            string username = Settings.GlobalSettings.Username;
            string servername = Settings.GlobalSettings.LastServerName;

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(servername))
            {
                return false;
            }

            string charactername = LastCharacterManager.GetLastCharacter(username, servername);

            if (string.IsNullOrWhiteSpace(charactername))
            {
                return false;
            }

            string file = GetProfileFilePath(username, servername, charactername);

            if (!File.Exists(file))
            {
                return false;
            }

            Profile profile = ConfigurationResolver.Load<Profile>(file, ProfileJsonContext.DefaultToUse.Profile);

            return profile?.WindowBorderless ?? false;
        }

        private static string GetProfileFilePath(string username, string servername, string charactername)
        {
            return Path.Combine(GetProfilePath(username, servername, charactername), "profile.json");
        }

        private static string GetProfilePath(string username, string servername, string charactername)
        {
            return Path.Combine(RootPath, username, servername, charactername);
        }

        internal static void Save(Profile profile, string path, string filename = "profile.json")
        {
            ConfigurationResolver.Save(profile, Path.Combine(path, filename), ProfileJsonContext.DefaultToUse.Profile);
            if (GlobalProfile != null)
            {
                ConfigurationResolver.Save(GlobalProfile, Path.Combine(RootPath, "globalprofile.json"), ProfileJsonContext.DefaultToUse.GlobalProfile);
            }
        }
    }
}
