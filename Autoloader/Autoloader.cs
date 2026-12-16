using Cysharp.Threading.Tasks;
using ModLoader;
using ModLoader.Framework;
using SteamQueries.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CheeseMods.Autoloader
{
    public static class AutoloaderModManager
    {
        public class ManagedMods
        {
            public ulong modId;
            public string modName;
            public bool loaded;
            public bool userLoaded;
            public bool autoLoaded;
            public bool toBeLoaded;
            public bool toBeUnloaded;

            public string Name => modName;
            public string FullName => $"{modName}({modId})";

            public List<VtolMod> dependants = new List<VtolMod>();

            public ManagedMods(ulong id, string name)
            {
                modId = id;
                modName = name;
            }
        }

        public static List<ManagedMods> managedMods = new List<ManagedMods>();
        public static List<SteamQueries.Models.SteamItem> subscribedItems = new List<SteamQueries.Models.SteamItem>();

        public static void AddDependancy(VtolMod owner, ulong modId, string modName)
        {
            Debug.Log(AutoloaderConsts.autoloaderLogPrefix + $"{owner.name} requires {modName}({modId})");
            ManagedMods managedMod = managedMods.FirstOrDefault(m => m.modId == modId);

            if (managedMod == null)
            {
                managedMod = new ManagedMods(modId, modName);
                managedMods.Add(managedMod);
            }

            managedMod.dependants.Add(owner);
        }

        public static void RemoveDependancy(VtolMod owner, ulong modId)
        {
            Debug.Log(AutoloaderConsts.autoloaderLogPrefix + $"{owner.name} no longer requires {modId}");
            ManagedMods managedMod = managedMods.FirstOrDefault(m => m.modId == modId);
            managedMod.dependants.Remove(owner);
        }

        public static void RemoveAllDependancies(VtolMod owner)
        {
            Debug.Log(AutoloaderConsts.autoloaderLogPrefix + $"{owner.name} no longer requires any dependancies...");
            foreach (ManagedMods managedMod in managedMods)
            {
                if (managedMod.dependants.Contains(owner))
                {
                    Debug.Log(AutoloaderConsts.autoloaderLogPrefix + $"{owner.name} no longer requires {managedMod.FullName}");
                    managedMod.dependants.Remove(owner);
                }
            }
        }

        private static void UpdateModState()
        {
            foreach (ManagedMods managedMod in managedMods)
            {
                managedMod.loaded = false;
            }

            foreach (KeyValuePair<string, LoadedItem> loadedItem in ModLoader.ModLoader.Instance._loadedItems)
            {
                ManagedMods managedMod = managedMods.FirstOrDefault(m => m.modId == loadedItem.Value.Item.PublishFieldId);

                if (managedMod == null)
                {
                    managedMod = new ManagedMods(loadedItem.Value.Item.PublishFieldId, loadedItem.Value.Item.Title);
                    managedMods.Add(managedMod);
                    managedMod.userLoaded = true;
                }

                managedMod.modName = loadedItem.Value.Item.Title;
                managedMod.loaded = true;
            }

            foreach (ManagedMods managedMod in managedMods)
            {   
                if (managedMod.loaded && managedMod.autoLoaded == false)
                {
                    managedMod.userLoaded = true;
                }
            }

            foreach (ManagedMods managedMod in managedMods)
            {
                Debug.Log(AutoloaderConsts.autoloaderLogPrefix + $"Managed mod: {managedMod.FullName} is: loaded({managedMod.loaded}) userloaded({managedMod.userLoaded}) autoloaded({managedMod.autoLoaded}) with {managedMod.dependants.Count} dependants...");
            }
        }

        private static void UpdateSuscribedMods()
        {
            subscribedItems = FindSteamItems().ToList();
        }

        public static ApplyModsResult ApplyMods()
        {
            Debug.Log(AutoloaderConsts.autoloaderLogPrefix + $"Applying mods!");
            UpdateModState();
            UpdateSuscribedMods();
            ApplyModsResult result = ApplyModsResult.Success;

            foreach (ManagedMods managedMod in managedMods)
            {
                if (managedMod.loaded == false && managedMod.dependants.Count > 0)
                {
                    Debug.Log(AutoloaderConsts.autoloaderLogPrefix + $"{managedMod.FullName} needs to be loaded");
                    managedMod.toBeLoaded = true;
                }
                if (managedMod.loaded == true && managedMod.dependants.Count == 0 && !managedMod.userLoaded)
                {
                    Debug.Log(AutoloaderConsts.autoloaderLogPrefix + $"{managedMod.FullName} needs to be unloaded");
                    managedMod.toBeUnloaded = false;
                }
            }


            foreach (ManagedMods managedMod in managedMods)
            {
                if (managedMod.toBeLoaded)
                {
                    SteamItem item = subscribedItems.FirstOrDefault(i => i.PublishFieldId == managedMod.modId);
                    if (item != null)
                    {
                        try
                        {
                            Debug.Log(AutoloaderConsts.autoloaderLogPrefix + $"loading {managedMod.FullName}");
                            ModLoader.ModLoader.Instance.LoadSteamItem(item);
                            managedMod.autoLoaded = true;
                        }
                        catch (Exception e)
                        {
                            result = ApplyModsResult.LoadingError;
                            Debug.LogError(e);
                        }
                    }
                    else
                    {
                        Debug.LogError("Item is not subscribed, cannot load it!!!");
                        result = ApplyModsResult.NeedsDownload;
                    }
                }
                if (managedMod.toBeUnloaded)
                {
                    SteamItem item = subscribedItems.FirstOrDefault(i => i.PublishFieldId == managedMod.modId);
                    if (item != null)
                    {
                        Debug.Log(AutoloaderConsts.autoloaderLogPrefix + $"unloading {managedMod.FullName}");
                        ModLoader.ModLoader.Instance.DisableSteamItem(item);
                        managedMod.autoLoaded = false;
                    }
                    else
                    {
                        Debug.LogError("Item is not subscribed, cannot unload it???");
                    }
                }
            }

            foreach (ManagedMods managedMod in managedMods)
            {
                managedMod.toBeLoaded = false;
                managedMod.toBeUnloaded = false;
            }

            Debug.Log(AutoloaderConsts.autoloaderLogPrefix + $"Mods are correctly configured! Ready!");
            return result;
        }

        public static IReadOnlyCollection<SteamItem> FindSteamItems()
        {
            Debug.Log(AutoloaderConsts.autoloaderLogPrefix + "finding steam items...");

            int currentPage = 1;
            const int maxPages = 100;
            List<SteamItem> returnValue = new List<SteamItem>();

            while (currentPage < maxPages)
            {
                UniTask<GetSubscribedItemsResponse> pageResults = ModLoader.SteamQuery.SteamQueries.Instance.GetSubscribedItems(currentPage);
                if (pageResults.result == null)
                {
                    Debug.Log("pageResults were null");
                    break;
                }

                if (!pageResults.result.HasValues)
                {
                    Debug.Log("Get Subscribed Items didn't have any values");
                    break;
                }

                List<SteamItem> visibleItems = pageResults.result.Items;

                if (!visibleItems.Any())
                {
                    Debug.Log("Finished searching pages");
                    break;
                }

                returnValue.AddRange(visibleItems);
                Debug.Log($"Found {visibleItems.Count} mods on page {currentPage}");

                currentPage++;
            }

            return returnValue;
        }
    }
}
