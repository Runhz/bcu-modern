/*
    Copyright (c) 2017 Marcin Szeniak (https://github.com/Klocman/)
    Apache License Version 2.0
*/

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Klocman;

namespace WinUpdateHelper
{
    internal static class UpdateManager
    {
        private static dynamic CreateComInstance(string progId)
        {
            var comType = Type.GetTypeFromProgID(progId)
                ?? throw new COMException($"COM ProgID '{progId}' is not registered.");
            return Activator.CreateInstance(comType);
        }

        public static void UninstallUpdate(string updateId)
        {
            Console.WriteLine("Scanning updates...");
            dynamic wuaSession = CreateComInstance("Microsoft.Update.Session");
            dynamic wuaSearcher = wuaSession.CreateUpdateSearcher();
            dynamic wuaSearch =
                wuaSearcher.Search($"Type='Software' and IsInstalled=1 and UpdateID='{updateId}' and IsPresent=1");

            var updates = new List<dynamic>();
            foreach (dynamic update in wuaSearch.Updates)
                updates.Add(update);

            if (updates.Count == 0)
                throw new ArgumentException("Selected update was not found");

            var uninstallable = new List<dynamic>();
            var titles = new List<string>();
            foreach (dynamic update in updates)
            {
                if ((bool)update.IsUninstallable)
                {
                    uninstallable.Add(update);
                    titles.Add((string)update.Title);
                }
            }
            if (uninstallable.Count == 0)
                throw new ArgumentException("Selected update is not uninstallable");

            dynamic wuaInstaller = wuaSession.CreateUpdateInstaller();
            wuaInstaller.Updates = CreateComInstance("Microsoft.Update.UpdateColl");
            foreach (dynamic update in uninstallable)
                wuaInstaller.Updates.Add(update);

            Console.WriteLine("Uninstalling " + string.Join("; ", titles) + "...");
            WaitForInstallerBusy(wuaInstaller);
            dynamic result = wuaInstaller.Uninstall();
            WaitForInstallerBusy(wuaInstaller);

            switch ((int)result.ResultCode)
            {
                case 0: // orcNotStarted
                    throw new ArgumentException("Selected update is not uninstallable");
                case 1: // orcInProgress
                case 2: // orcSucceeded
                case 3: // orcSucceededWithErrors
                    break;
                case 4: // orcFailed
                    throw new COMException("Selected update is not uninstallable", (int)result.HResult);
                case 5: // orcAborted
                    throw new OperationCanceledException("Selected update is not uninstallable");
            }
            Console.WriteLine("Uninstall successful");
        }

        private static void WaitForInstallerBusy(dynamic wuaInstaller)
        {
            var count = 0;
            // Wait for some seconds
            while ((bool)wuaInstaller.IsBusy && count++ < 30) Thread.Sleep(250);
            if (count >= 20)
                throw new TimeoutException("Update installer is busy");
        }

        public static void WriteUpdateList()
        {
            dynamic wuaSession = CreateComInstance("Microsoft.Update.Session");
            dynamic wuaSearcher = wuaSession.CreateUpdateSearcher();
            dynamic wuaSearch = wuaSearcher.Search("IsInstalled=1 and IsPresent=1 and Type='Software'");

            foreach (dynamic update in wuaSearch.Updates)
            {
                dynamic id = update.Identity;

                var result = HelperTools.KeyValueListToConsoleOutput(new List<KeyValuePair<string, object>>
                {
                    new("UpdateID", (object)id.UpdateID),
                    new("RevisionNumber", (object)id.RevisionNumber),

                    new("Title", (object)update.Title),
                    new("IsUninstallable", (object)update.IsUninstallable),

                    new("SupportUrl", (object)update.SupportUrl),

                    new("MinDownloadSize", (object)update.MinDownloadSize),
                    new("MaxDownloadSize", (object)update.MaxDownloadSize),
                    new("LastDeploymentChangeTime", (object)update.LastDeploymentChangeTime)
                });

                Console.WriteLine(result);
            }
        }
    }
}