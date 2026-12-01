using Barotrauma.Items.Components;
using HarmonyLib;
using JetBrains.Annotations;
using Label = Barotrauma.Label;

namespace YAMJCS;

internal static partial class PatchTargets {
    internal static MethodBase Item_Name_Get =>
        AccessTools.PropertyGetter(
            typeof(Item),
            nameof(Item.Name)) ??
        throw new Exception("Item.Name {get} not found");
        
    internal static MethodBase Item_Description_Get =>
        AccessTools.PropertyGetter(
            typeof(Item),
            nameof(Item.Description)) ??
        throw new Exception("Item.Description {get} not found");
        
    internal static MethodBase Item_GetHUDTexts =>
        AccessTools.Method(
            typeof(Item),
            nameof(Item.GetHUDTexts)) ??
        throw new Exception("Item.GetHUDTexts() not found");
        
    internal static MethodBase ItemContainer_GetUILabel =>
        AccessTools.DeclaredMethod(
            typeof(ItemContainer),
            nameof(ItemContainer.GetUILabel)) ??
        throw new Exception("ItemContainer.GetUILabel() not found");

    internal static MethodBase ItemContainer_CreateGUI =>
        AccessTools.DeclaredMethod(
            typeof(ItemContainer),
            "CreateGUI") ??
        throw new Exception("ItemContainer.CreateGUI() not found");

    internal static MethodBase ItemContainer_UpdateHUDComponentSpecific =>
        AccessTools.DeclaredMethod(
            typeof(ItemContainer),
            nameof(ItemContainer.UpdateHUDComponentSpecific)) ??
        throw new Exception("ItemContainer.UpdateHUDComponentSpecific() not found");
        
    internal static MethodBase GameSession_EndRound =>
        AccessTools.Method(
            typeof(GameSession),
            nameof(GameSession.EndRound)) ??
        throw new Exception("GameSession.EndRound() not found");
        
    internal static MethodBase ItemContainer_DrawContainedItems =>
        AccessTools.DeclaredMethod(
            typeof(ItemContainer),
            nameof(ItemContainer.DrawContainedItems)) ??
        throw new Exception("ItemContainer.DrawContainedItems() not found");
}

internal static class Appraisal {
    private static readonly (Identifier[] itemTag, Identifier[] appraisalTalents, string langTag)[] itemCategories = [
        // tags higher on the list take priority
        ([Id("textdisplay")], 
            [Id("yamjSpeechCombat"), Id("yamjSpeechAdvanced")],  
            "textdisplay"),
            
        ([Id("bottle")],
            [Id("yamjSpeechBasic"), Id("yamjSpeechAdvanced")],
            "bottle"),
            
        ([Id("stick"), Id("reactorfuel")],
            [Id("yamjSpeechBasic"), Id("yamjCanUseTools")],
            "stick"),
            
        ([Id("weapon")], 
            [Id("yamjSpeechCombat"), Id("yamjSpeechAdvanced")],  
            "weapon"),
            
        ([Id("tool")],
            [Id("yamjCanUseTools"), Id("yamjSpeechBasic"), Id("yamjSpeechAdvanced")],   
            "repairTool"),
            
        ([Id("ore")],
            [Id("yamjSpeechAdvanced")],
            "ore"),
            
        ([Id("clothing")],
            [Id("yamjSpeechAdvanced")],
            "clothing"),
            
        ([Id("deepdiving")],
            [Id("yamjSpeechAdvanced")],
            "deepdiving"),
            
        ([Id("medical"), Id("chem")],
            [Id("yamjBondDoctor")],
            "medichem"),
            
        ([Id("ammobox")],
            [Id("yamjSpeechCombat"), Id("yamjSpeechAdvanced")],
            "ammobox"),
            
        ([Id("handheldammo")],
            [Id("yamjSpeechCombat"), Id("yamjSpeechAdvanced")],
            "ammosmall"),
            
        ([Id("scooter")],
            [Id("yamjSpeechAdvanced")],
            "scooter"),
            
        ([Id("alienartifact")],
            [Id("yamjSpeechAdvanced")],
            "alienlarge"),
            
        ([Id("smallalienartifact")],
            [Id("yamjSpeechAdvanced")],
            "aliensmall"),
        
        ([Id("helmet")],
            [Id("yamjSpeechAdvanced"), Id("yamjSpeechCombat")],
            "helmet"),
            
        ([Id("sonar"), Id("smalldevice"), Id("detonator"), Id("scanner")],
            [Id("yamjSpeechAdvanced")],
            "smalldevice"),
            
        ([Id("sensor")],
            [Id("yamjSpeechAdvanced")],
            "sensor"),
            
        ([Id("turretammosource"), Id("pump"), Id("sonartransducer"), Id("machine"), Id("battery"), Id("batterycellrecharger"), Id("supercapacitor")],
            [Id("yamjSpeechAdvanced"), Id("yamjSpeechCombat")],
            "machine"),
            
        ([Id("computer"), Id("command")],
            [Id("yamjSpeechAdvanced"), Id("yamjBondCaptain")],
            "computer"),
            
        ([Id("door")],
            [Id("yamjSpeechBasic"), Id("yamjSpeechAdvanced")],
            "door"),
            
        ([Id("circuitboxcomponent"), Id("signal"), Id("mobilebattery")],
            [Id("yamjSpeechAdvanced")],
            "tech")
    ];

    private static readonly Dictionary<Identifier, Identifier[]> additionalTagTable = new() {
        [Id("textdisplay")] = [Id("textdisplay")],
        [Id("radiojammer")] = [Id("smalldevice")],
        [Id("handhelditemfinder")] = [Id("smalldevice")],
        [Id("reactorpda")] = [Id("smalldevice")],
        [Id("weldingfueltank")] = [Id("bottle")],
        [Id("incendiumfueltank")] = [Id("bottle")],
        [Id("oxygentank")] = [Id("bottle")],
        [Id("oxygenitetank")] = [Id("bottle")],
        [Id("circuitbox")] = [Id("machine")],
        [Id("chargingdock")] = [Id("machine")],
        [Id("terminal")] = [Id("computer")],
        [Id("handheldterminal")] = [Id("computer")],
        [Id("outpostterminal")] = [Id("computer")],
        [Id("flare")] = [Id("stick")],
        [Id("alienflare")] = [Id("stick")],
        [Id("glowstick")] = [Id("stick")],
        [Id("flashlight")] = [Id("stick")],
        [Id("stunbaton")] = [Id("stick")],
        [Id("cigar")] = [Id("stick")],
        [Id("depletedfuel")] = [Id("stick")],
    };

    private static Identifier Id(string str) {
        return str.ToIdentifier();
    }
    
    private static readonly Dictionary<Identifier, Identifier[]?> inferredTagCache = new();
    private static readonly Dictionary<string, ItemPrefab?> artPrefabCache = new();
    internal static readonly Dictionary<ItemContainer, GUITextBlock> ContainerCache = new();
    
    
    internal static string? ResolveDumbKey(Item? item) {
        if (item is null) { return null; }
        if (!YAMJConfig.AppraisalEnabled) { return null; }//null skips this whole feature
        
        if (item.HasTag(YAMJ.RaptorOnlyTag)) { return null; } //any item that is FOR raptors is auto-identified 
        
        Identifier[]? additionalTags = GetAdditionalTags(item);
        Identifier[]? inferredTags = InferTags(item);
        
        string? key = null;
        foreach ((Identifier[] itemTags, Identifier[] appraisalTalents, string langTag) in itemCategories) {
            if (!HasAnyTag(item, itemTags, additionalTags, inferredTags)) { continue; }
            if (YAMJ.HasAnyTalent(Character.Controlled, appraisalTalents)) { return null; } //any identifiable category identifies the item 
            key ??= langTag; //remember the first unidentifiable match and keep looking 
        }

        return key;
    }

    //yes i know Item.HasTag(IEnumerable<>) exists, this is cheaper on allocation 
    private static bool HasAnyTag(Item item, Identifier[] tags, Identifier[]? additionalTags, Identifier[]? inferredTags) {
        foreach (Identifier tag in tags) {
            if (item.HasTag(tag)) { return true; }
            if (ContainsTag(additionalTags, tag)) { return true; }
            if (ContainsTag(inferredTags, tag)) { return true; }
        }
        return false;
    }
    
    private static bool ContainsTag(Identifier[]? tags, Identifier tag) {
        return tags is not null && Array.IndexOf(tags, tag) >= 0;
    }
    
    private static Identifier[]? GetAdditionalTags(Item item) {
        additionalTagTable.TryGetValue(item.Prefab.Identifier, out Identifier[]? tags);
        return tags;
    }
    
    //tags worked out from the item's components, built the first time a prefab is seen and cached
    private static Identifier[]? InferTags(Item item) {
        Identifier prefabId = item.Prefab.Identifier;
        if (inferredTagCache.TryGetValue(prefabId, out Identifier[]? cached)) { return cached; }

        List<Identifier>? inferred = null;
        if (IsHelmet(item)) { (inferred ??= new()).Add("helmet".ToIdentifier()); }

        Identifier[]? result = inferred?.ToArray();
        inferredTagCache[prefabId] = result; //null cached, so items with nothing to infer don't re-run 
        return result;
    }

    //worn on the head and resists at least one kind of damage
    private static bool IsHelmet(Item item) {
        Wearable? wearable = item.GetComponent<Wearable>();
        if (wearable is null) { return false; }

        bool isHeadSlot = false;
        foreach (InvSlotType slotType in wearable.AllowedSlots) {
            if (slotType.HasFlag(InvSlotType.Head)) {
                isHeadSlot = true;
                break;
            }
        }
        if (!isHeadSlot) { return false; }

        foreach (DamageModifier damageModifier in wearable.DamageModifiers) {
            if (damageModifier.DamageMultiplier < 0.8f) {
                return true;
            }
        }
        return false;
    }


    private static ItemPrefab? GetDumbPrefab(string key) {
        if (artPrefabCache.TryGetValue(key, out ItemPrefab? cached)) { return cached; }
        //initialize if not cached
        ItemPrefab.Prefabs.TryGet(("yamjdumb" + key).ToIdentifier(), out ItemPrefab? prefab);
        if (prefab is null) { YAMJ.Log($"Sprite source prefab 'yamjdumb{key}' not found."); }

        artPrefabCache[key] = prefab; //null is cached too, so a missing prefab doesn't spam lookups
        return prefab;
    }
    
    //replacement for the item's in-world sprite
    internal static Sprite? GetWorldSprite(Item item) {
        string? key = ResolveDumbKey(item);
        if (key is null) { return null; }

        Sprite? sprite = GetDumbPrefab(key)?.Sprite;
        sprite?.EnsureLazyLoaded();
        return sprite;
    }
    
    //replacement for the item's inventory icon
    internal static Sprite? GetInventorySprite(Item item) {
        string? key = ResolveDumbKey(item);
        if (key is null) { return null; }

        ItemPrefab? prefab = GetDumbPrefab(key);
        if (prefab is null) { return null; }

        Sprite? sprite = prefab.InventoryIcon ?? prefab.Sprite;
        sprite?.EnsureLazyLoaded();
        return sprite;
    }

    internal static void ClearCache() {
        artPrefabCache.Clear();
        inferredTagCache.Clear();
        ContainerCache.Clear();
    }
}

[HarmonyPatch] //swaps the inventory icon of some items
internal static class ItemOverrideInventorySpriteGet {
    static MethodBase TargetMethod() => PatchTargets.Item_OverrideInventorySprite_Get;

    static void Postfix(Item __instance, ref Sprite? __result) {
        Character? controlled = Character.Controlled;
        if (!YAMJ.IsPlayerRaptor(controlled)) { return; }
        
        if (__result is not null) { return; } //something already set an override, leave it alone? not sure when this happens normally
        
        __result = Appraisal.GetInventorySprite(__instance);
    }
}

[HarmonyPatch] //swaps the in-world sprite of some items
internal static class ItemDrawSpriteSwap {
    static MethodBase TargetMethod() => PatchTargets.Item_Draw;

    static void Prefix(Item __instance, ref Sprite? ___activeSprite, out Sprite? __state) {
        __state = null;
        Character? controlled = Character.Controlled;
        if (!YAMJ.IsPlayerRaptor(controlled)) { return; }
        
        if (___activeSprite is null) { return; } //spriteless item, don't give it one

        Sprite? replacement = Appraisal.GetWorldSprite(__instance);
        if (replacement is null || ReferenceEquals(replacement, ___activeSprite)) { return; }

        __state = ___activeSprite;
        ___activeSprite = replacement;
    }

    static void Postfix(ref Sprite? ___activeSprite, Sprite? __state) {
        if (__state is null) { return; }
        ___activeSprite = __state; //return to original
    }
}

[HarmonyPatch] //changes the display name of some items
internal static class ItemNameGet {
    static MethodBase TargetMethod() => PatchTargets.Item_Name_Get;

    static bool Prefix(Item __instance, ref string __result) {
        Character? controlled = Character.Controlled;
        if (!YAMJ.IsPlayerRaptor(controlled)) { return true; }
        
        string? key = Appraisal.ResolveDumbKey(__instance);
        if (key is not null) {
            __result = TextManager.Get("entityname.dumb." + key).Value;
            return false;
        }
        return true;
    }
}

[HarmonyPatch] //changes the description of some items
internal static class ItemDescGet {
    static MethodBase TargetMethod() => PatchTargets.Item_Description_Get;

    static bool Prefix(Item __instance, ref string __result) {
        Character? controlled = Character.Controlled;
        if (!YAMJ.IsPlayerRaptor(controlled)) { return true; }

        string? key = Appraisal.ResolveDumbKey(__instance);
        if (key is not null) {
            __result = TextManager.Get("entitydescription.dumb." + key).Value;
            return false;
        }
        return true;
    }
}

[HarmonyPatch] //changes the on-hover name display for in-world items
internal static class ItemGetHUDTexts {
    static MethodBase TargetMethod() => PatchTargets.Item_GetHUDTexts;

    static void Postfix(Item __instance, List<ColoredText> __result) {
        if (!YAMJ.IsPlayerRaptor(Character.Controlled)) { return; }

        string? key = Appraisal.ResolveDumbKey(__instance);
        if (key is null) { return; }

        string name = TextManager.Get("entityname.dumb." + key).Value;
        int stackCount = __instance.DroppedStack.Count();
        if (stackCount > 0) { name += $" x{stackCount}"; } //restore vanilla stack suffix

        ColoredText original = __result[0];
        __result[0] = new ColoredText(name, original.Color, original.IsCommand, original.IsError);
    }
}

[HarmonyPatch] //changes the way container ui labels are retrieved (only fires on initial item load)
internal static class ItemContainerGetUILabel {
    static MethodBase TargetMethod() => PatchTargets.ItemContainer_GetUILabel;

    static bool Prefix(ItemContainer __instance, ref LocalizedString __result) {
        if (__instance.UILabel is not null) { return true; } //has custom label, not item name
        if (!YAMJ.IsPlayerRaptor(Character.Controlled)) { return true; }

        __result = __instance.Item.Name; //uses Item.Name{get} patch above
        return false;
    }
}

[HarmonyPatch] //tracks container UI header label for overwriting (only fires on initial item load)
internal static class ItemContainerCreateGUI {
    static MethodBase TargetMethod() => PatchTargets.ItemContainer_CreateGUI;

    static void Postfix(ItemContainer __instance) {
        //the header is the first text block that CreateGUI makes
        GUITextBlock? label = __instance.GuiFrame?.GetAllChildren<GUITextBlock>().FirstOrDefault();
        if (label is null) { return; }
        Appraisal.ContainerCache[__instance] = label;
    }
}

[HarmonyPatch] //overwrites container UI labels
internal static class ItemContainerUpdateHUD {
    static MethodBase TargetMethod() => PatchTargets.ItemContainer_UpdateHUDComponentSpecific;

    static void Postfix(ItemContainer __instance) {
        if (!Appraisal.ContainerCache.TryGetValue(__instance, out GUITextBlock? label)) { return; }
        label.Text = __instance.GetUILabel();
    }
}

[HarmonyPatch] //cleans up container cache between rounds
internal static class ClearContainerLabels {
    static MethodBase TargetMethod() => PatchTargets.GameSession_EndRound;

    static void Postfix() {
        Appraisal.ContainerCache.Clear();
    }
}

[HarmonyPatch] //swaps the sprites of items drawn in-world inside containers
internal static class ItemContainerDrawContainedSpriteSwap {
    static MethodBase TargetMethod() => PatchTargets.ItemContainer_DrawContainedItems;

    private static readonly List<(Item item, Sprite original)> swapped = new();

    static void Prefix(ItemContainer __instance, out int __state) {
        __state = swapped.Count;
        if (!YAMJ.IsPlayerRaptor(Character.Controlled)) { return; }

        foreach (ItemContainer.ContainedItem contained in __instance.containedItems) {
            Item? item = contained.Item;
            Sprite? original = item?.activeSprite;
            if (item is null || original is null) { continue; }

            Sprite? replacement = Appraisal.GetWorldSprite(item);
            if (replacement is null || ReferenceEquals(replacement, original)) { continue; }

            swapped.Add((item, original));
            item.activeSprite = replacement;
        }
    }

    static void Finalizer(int __state) {
        for (int i = swapped.Count - 1; i >= __state; i--) {
            (Item item, Sprite original) = swapped[i];
            item.activeSprite = original;
        }
        swapped.RemoveRange(__state, swapped.Count - __state);
    }
}