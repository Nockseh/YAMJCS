using System.Globalization;
using System.Reflection;
using System.Xml.Linq;
using Barotrauma;
using Barotrauma.Plugins;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace YAMJCS;

internal static class YAMJConfig {
    private const string ConfigTokenPrefix = "yamjConfig.";
    private const string ConfigOverrideAttribute = "configoverride";
    private static readonly MethodInfo? TalentDescriptionSetter = AccessTools.PropertySetter(typeof(TalentPrefab), nameof(TalentPrefab.Description));
    private static readonly FieldInfo? AfflictionConfigElement = AccessTools.Field(typeof(AfflictionPrefab), nameof(AfflictionPrefab.configElement));
    private static readonly FieldInfo? AfflictionEffects = AccessTools.Field(typeof(AfflictionPrefab), nameof(AfflictionPrefab.effects));
    
#region C# Settings
    // Shared Settings
        //feature toggles
    internal static bool HungerEnabled => GetBool("HungerEnabled") ?? true;
    internal static bool SpeechRestrictionsEnabled => GetBool("SpeechRestrictionsEnabled") ?? true;
    internal static bool AppraisalEnabled => GetBool("AppraisalEnabled") ?? true;
    internal static bool AnimOverrideEnabled => GetBool("AnimOverrideEnabled") ?? true;
        //performance
    internal static float DigestionUpdateInterval => GetFloat("DigestionUpdateInterval") ?? 2f;
    internal static float CaptainProxUpdateInterval => GetFloat("CaptainProxUpdateInterval") ?? 2f;
        //hunger 
    internal static float HungerRate => GetFloat("HungerRate") ?? 0.015f;
    internal static float EatingHungerReduction => GetFloat("EatingHungerReduction") ?? 4f;
        //digestion on raptor 
    internal static float BasicFoodHungerReduction => GetFloat("BasicFoodHungerReduction") ?? 1.0f;
    internal static float EngineerFoodHungerReduction => GetFloat("EngineerFoodHungerReduction") ?? 0.1f;
    internal static float ReactiveGainRate => GetFloat("ReactiveGainRate") ?? 0.12f;
    internal static float MechanicFoodHungerReduction => GetFloat("MechanicFoodHungerReduction") ?? 0.1f;
    internal static float DoctorFoodHungerReduction => GetFloat("DoctorFoodHungerReduction") ?? -0.1f;
        //digestion on item 
    internal static float BasicFoodConditionReduction => GetFloat("BasicFoodConditionReduction") ?? 1.0f;
    internal static float EngineerFoodConditionReduction => GetFloat("EngineerFoodConditionReduction") ?? 0.01f;
    internal static float MechanicFoodConditionReduction => GetFloat("MechanicFoodConditionReduction") ?? 0.2f;
    internal static float DoctorFoodConditionReduction => GetFloat("DoctorFoodConditionReduction") ?? -0.01f;
        //talents 
    internal static float RaptorVisionRange => GetFloat("RaptorVisionRange") ?? 1500f;
    internal static float OreVisionRange => GetFloat("OreVisionRange") ?? 5000f;
    internal static bool RaptorVisionShowDead => GetBool("RaptorVisionShowDead") ?? true;
    internal static float CanOpenerDamageBonus => GetFloat("CanOpenerDamageBonus") ?? 3.00f;
    internal static float ShrapnelSpitCost => GetFloat("ShrapnelSpitCost") ?? 30f;
    internal static float HandlerMarkDuration => GetFloat("HandlerMarkDuration") ?? 15f;
    internal static float DoctorBondInfectionHealFraction => GetFloat("DoctorBondInfectionHealFraction") ?? 0.5f;
    internal static float TeslaHarnessRetaliateAbsorb => GetFloat("TeslaHarnessRetaliateAbsorb") ?? 0.15f;
    internal static float TeslaHarnessRetaliateCost => GetFloat("TeslaHarnessRetaliateCost") ?? 20f;
    internal static float TeslaHarnessRetaliateStun => GetFloat("TeslaHarnessRetaliateStun") ?? 0.5f;
    internal static float TeslaHarnessRetaliateBurn => GetFloat("TeslaHarnessRetaliateBurn") ?? 15f;
        //combat 
    internal static float PoisonBiteChance => GetFloat("PoisonBiteChance") ?? 0.40f;
    internal static float PoisonBiteNeuro => GetFloat("PoisonBiteNeuro") ?? 5f;
        //player raptors
    internal static float ClimbSpeedMultiplier => GetFloat("ClimbSpeedMultiplier") ?? 0.5f;
    internal static float MaxVitality => GetFloat("MaxVitality") ?? 250f;
    internal static float Incoming_bitewounds => GetFloat("Incoming_bitewounds") ?? 1.00f;
    internal static float Incoming_blunttrauma => GetFloat("Incoming_blunttrauma") ?? 1.00f;
    internal static float Incoming_explosiondamage => GetFloat("Incoming_explosiondamage") ?? 1.00f;
    internal static float Incoming_gunshotwound => GetFloat("Incoming_gunshotwound") ?? 1.00f;
    internal static float Incoming_lacerations => GetFloat("Incoming_lacerations") ?? 1.00f;
    internal static float Incoming_stun => GetFloat("Incoming_stun") ?? 1.00f;
    internal static float Incoming_burn => GetFloat("Incoming_burn") ?? 1.00f;
    internal static float Incoming_acidburn => GetFloat("Incoming_acidburn") ?? 1.00f;
    internal static float Incoming_bleeding => GetFloat("Incoming_bleeding") ?? 1.00f;
        //sleep 
    //(XML only) 
    
    // Client Settings 
    #if CLIENT
        private static readonly KeyOrMouse DefaultRaptorVisionKey = Keys.V;
        private static readonly KeyOrMouse DefaultQuickChatKey = Keys.B;
        private static readonly Color DefaultRaptorVisionColor = new Color(255, 127, 0, 255);
        private static readonly Color DefaultOreVisionColor = new Color(90, 255, 200, 255);
        
        internal static KeyOrMouse RaptorVisionKey => GetKey("RaptorVisionKey") ?? DefaultRaptorVisionKey;
        internal static KeyOrMouse QuickChatKey => GetKey("QuickChatKey") ?? DefaultQuickChatKey;
        
        private static ColorSetting? raptorVisionColorSetting;
        private static ColorSetting? oreVisionColorSetting;

        internal static Color RaptorVisionColor => raptorVisionColorSetting?.Color ?? DefaultRaptorVisionColor;
        internal static Color OreVisionColor    => oreVisionColorSetting?.Color    ?? DefaultOreVisionColor;
    #endif
    
#endregion
    
    //settings binding
    private static ISettingsService? settingsService;
    private static readonly Dictionary<string, ISetting> boundSettings = new();
    private static readonly List<SettingGroup> settingGroups = new();
    
    //my re-implementation of categories
    private class SettingGroup {
        internal string Key = string.Empty;
        internal readonly List<ISetting> Settings = new();
    }

    private static void BeginSettingGroup(string categoryName) {
        settingGroups.Add(new SettingGroup() {Key = categoryName}); //settings added afterwards via Bind()
    }
    
    internal static void RegisterSettings(ISettingsService service) {
        boundSettings.Clear();
        settingGroups.Clear();
        settingsService = service;
        
        // --- Features ---
        BeginSettingGroup("Features");
        RegisterBool("HungerEnabled",             true);
        RegisterBool("SpeechRestrictionsEnabled", true);
        RegisterBool("AppraisalEnabled",          true);
        RegisterBool("AnimOverrideEnabled",       true);

        // --- Performance ---
        BeginSettingGroup("Performance");
        RegisterFloat("CaptainProxUpdateInterval", 2.0f,    0.25f,     10.0f,    0.25f);
        RegisterFloat("DigestionUpdateInterval",   2.0f,     0.5f,     30.0f,     0.5f);

        // --- Hunger ---
        BeginSettingGroup("Hunger");
        RegisterFloat("HungerRate",                    0.015f,     0.0f,      0.5f,   0.005f);
        RegisterFloat("EatingHungerReduction",           4.0f,     0.0f,     20.0f,     0.2f);
        RegisterFloat("BasicFoodHungerReduction",        1.0f,     0.0f,     20.0f,     0.2f);
        RegisterFloat("EngineerFoodHungerReduction",     0.1f,     0.0f,      5.0f,    0.05f);
        RegisterFloat("ReactiveGainRate",               0.12f,     0.0f,      2.0f,    0.02f);
        RegisterFloat("MechanicFoodHungerReduction",     0.1f,    -5.0f,      5.0f,     0.1f);
        RegisterFloat("DoctorFoodHungerReduction",      -0.1f,    -5.0f,      5.0f,     0.1f);
        RegisterFloat("BasicFoodConditionReduction",     1.0f,     0.0f,     20.0f,     0.2f);
        RegisterFloat("EngineerFoodConditionReduction", 0.01f,     0.0f,      1.0f,    0.01f);
        RegisterFloat("MechanicFoodConditionReduction",  0.2f,     0.0f,     10.0f,     0.1f);
        RegisterFloat("DoctorFoodConditionReduction",  -0.01f,    -0.5f,      0.5f,    0.01f);

        // --- Talents ---
        BeginSettingGroup("Talents");
        RegisterFloat("RaptorVisionRange",                1500.0f,     0.0f,   8000.0f,     125f);
        RegisterBool("RaptorVisionShowDead",            true);
        RegisterFloat("OreVisionRange",                   5000.0f,  2000.0f,  20000.0f,     200f);
        RegisterFloat("CanOpenerDamageBonus",               3.00f,     0.0f,    10.00f,    0.25f, AsPercentString);
        RegisterFloat("FamiliarWatersDamageBonus",          0.25f,     0.0f,     5.00f,    0.05f, AsPercentString);
        RegisterFloat("DoctorBondBurnResist",               0.10f,    0.00f,     1.00f,    0.01f, AsPercentString);
        RegisterFloat("DoctorBondPoisonResist",             0.10f,    0.00f,     1.00f,    0.01f, AsPercentString);
        RegisterFloat("DoctorBondDebuffResist",             0.25f,    0.00f,     1.00f,    0.01f, AsPercentString);
        RegisterFloat("DoctorBondInfectionDuration",          45f,       5f,      180f,       1f, AsIntegerString);
        RegisterFloat("DoctorBondInfectionCooldown",         120f,       0f,      600f,       5f, AsIntegerString);
        RegisterFloat("DoctorBondInfectionHealFraction",    0.50f,    0.00f,     1.00f,    0.01f, AsPercentString);
        RegisterFloat("ShrapnelSpitCost",                     30f,       0f,      100f,       1f);
        RegisterFloat("ShrapnelLacerations",                  12f,       0f,      100f,       1f);
        RegisterFloat("ShrapnelBleeding",                      5f,       0f,      100f,       1f);
        RegisterFloat("ReactiveBurnRate",                    1.0f,     0.0f,    100.0f,       1f);
        RegisterFloat("TeslaHarnessShockResist",             0.8f,     0.0f,      1.0f,    0.01f, AsPercentString);
        RegisterFloat("TeslaHarnessChargeInRate",              1f,       0f,      100f,       1f);
        RegisterFloat("TeslaHarnessChargeOutRate",          -1.0f,    -100f,        0f,       1f);
        RegisterFloat("TeslaHarnessRetaliateAbsorb",        0.15f,    0.00f,     1.00f,    0.01f, AsPercentString);
        RegisterFloat("TeslaHarnessRetaliateBurn",            15f,       0f,      100f,       1f);
        RegisterFloat("TeslaHarnessRetaliateCost",            20f,       0f,      100f,       1f);
        RegisterFloat("TeslaHarnessRetaliateStun",           0.5f,     0.0f,     10.0f,     0.1f);
        RegisterFloat("ChargedBiteDamageBonus",             0.50f,    0.00f,    10.00f,     0.1f, AsPercentString);
        RegisterFloat("ChargedBiteStun",                       6f,       0f,       30f,     0.5f);
        RegisterFloat("ChargedBiteCooldown",                  60f,       5f,      120f,       1f, AsIntegerString);
        RegisterFloat("ChargedBiteCooldownReward",             6f,       0f,      120f,       1f);
        RegisterFloat("HandlerMarkDuration",                  15f,       1f,       60f,       1f, AsIntegerString);
        RegisterFloat("ClearVisionRange",                   2000f,       0f,    20000f,     250f);
        RegisterFloat("CaptainProxBuffResist",               0.3f,     0.0f,      1.0f,    0.05f, AsPercentString);
        RegisterFloat("SicDuration",                          30f,       1f,      120f,       1f, AsIntegerString);
        RegisterFloat("SicCooldown",                         180f,       0f,      600f,       5f, AsIntegerString);
        RegisterFloat("SicMoveBonus",                       0.10f,     0.0f,      1.0f,    0.05f, AsPercentString);
        RegisterFloat("SicAttackBonus",                     0.25f,     0.0f,      2.0f,    0.05f, AsPercentString);
        RegisterFloat("SicStunResist",                       0.5f,     0.0f,      1.0f,    0.05f, AsPercentString);
        RegisterFloat("PoisonBiteChance",                   0.40f,    0.00f,     1.00f,    0.01f, AsPercentString);
        RegisterFloat("PoisonBiteNeuro",                       5f,       0f,      100f,       1f);

        // --- Player Raptors ---
        BeginSettingGroup("Raptors");
        RegisterFloat("ClimbSpeedMultiplier",     0.50f, 0.25f,  2.00f, 0.05f);
        RegisterFloat("MaxVitality",              250f,    50f,  1500f,   10f, AsIntegerString);
        RegisterFloat("Incoming_bitewounds",      1.00f, 0.00f, 10.00f, 0.05f, AsPercentString);
        RegisterFloat("Incoming_blunttrauma",     1.00f, 0.00f, 10.00f, 0.05f, AsPercentString);
        RegisterFloat("Incoming_explosiondamage", 1.00f, 0.00f, 10.00f, 0.05f, AsPercentString);
        RegisterFloat("Incoming_gunshotwound",    1.00f, 0.00f, 10.00f, 0.05f, AsPercentString);
        RegisterFloat("Incoming_lacerations",     1.00f, 0.00f, 10.00f, 0.05f, AsPercentString);
        RegisterFloat("Incoming_stun",            1.00f, 0.00f, 10.00f, 0.05f, AsPercentString);
        RegisterFloat("Incoming_burn",            1.00f, 0.00f, 10.00f, 0.05f, AsPercentString);
        RegisterFloat("Incoming_acidburn",        1.00f, 0.00f, 10.00f, 0.05f, AsPercentString);
        RegisterFloat("Incoming_bleeding",        1.00f, 0.00f, 10.00f, 0.05f, AsPercentString);
        
        // --- Sleep ---
        BeginSettingGroup("Sleep");
        RegisterFloat("SleepWindupTime",           5.0f,  0.0f, 30.0f,  0.5f);
        RegisterFloat("SleepHealSelfDamage",      0.16f, 0.00f, 1.00f, 0.01f);
        RegisterFloat("SleepHealSelfBurn",        0.10f, 0.00f, 1.00f, 0.01f);
        RegisterFloat("SleepHealSelfBleeding",    0.06f, 0.00f, 1.00f, 0.01f);
        RegisterFloat("SleepHealSelfBloodLoss",   0.10f, 0.00f, 1.00f, 0.01f);
        RegisterFloat("SleepHealOthersDamage",    0.08f, 0.00f, 1.00f, 0.01f);
        RegisterFloat("SleepHealOthersBurn",      0.05f, 0.00f, 1.00f, 0.01f);
        RegisterFloat("SleepHealOthersBleeding",  0.03f, 0.00f, 1.00f, 0.01f);
        RegisterFloat("SleepHealOthersBloodLoss", 0.05f, 0.00f, 1.00f, 0.01f);

        // --- Client-only ---
        #if CLIENT
            BeginSettingGroup("Client");
            raptorVisionColorSetting = RegisterColor("RaptorVisionColor", DefaultRaptorVisionColor);
            oreVisionColorSetting    = RegisterColor("OreVisionColor",    DefaultOreVisionColor);
            RegisterKeybind ("RaptorVisionKey",   Keys.V);
            RegisterKeybind ("QuickChatKey",      Keys.B);
            
            //override settings ui
            service.OverrideUI = BuildSettingsUI;
        #endif

        service.Load();

        YAMJ.Log($"Registered {boundSettings.Count} config settings.");
    }
    
    #if CLIENT
    private static void BuildSettingsUI(GUIFrame content) {
        foreach (SettingGroup group in settingGroups) {
            bool anyVisible = false;
            foreach (ISetting setting in group.Settings) {
                if (setting.ShowInUI) { anyVisible = true; break; }
            }
            if (!anyVisible) { continue; }

            _ = new GUITextBlock(
                new RectTransform(new Vector2(1f, 0.08f), content.RectTransform),
                (RichString)(" " + SettingGroupHeader(group.Key)),
                textColor: GUIStyle.TextColorNormal,
                font: GUIStyle.LargeFont,
                textAlignment: Alignment.BottomLeft,
                style: "GUIButton",
                color: GUIStyle.TextColorDim);

            foreach (ISetting setting in group.Settings) {
                if (setting.ShowInUI) { setting.AddUI(content); }
            }
        }
    }
    #endif

    internal static float GetIncomingMultiplier(AfflictionPrefab afflictionPrefab) {
        Identifier id = afflictionPrefab.Identifier;
        if (id == "bitewounds".ToIdentifier()) { return Incoming_bitewounds; }
        if (id == "blunttrauma".ToIdentifier()) { return Incoming_blunttrauma; }
        if (id == "explosiondamage".ToIdentifier()) { return Incoming_explosiondamage; }
        if (id == "gunshotwound".ToIdentifier()) { return Incoming_gunshotwound; }
        if (id == "lacerations".ToIdentifier()) { return Incoming_lacerations; }
        if (id == "burn".ToIdentifier()) { return Incoming_burn; }
        if (id == "acidburn".ToIdentifier()) { return Incoming_acidburn; }
        if (id == "bleeding".ToIdentifier()) { return Incoming_bleeding; }
        if (id == "stun".ToIdentifier()) { return Incoming_stun; }
        return 1f;
    }

    private static LocalizedString Label(string name) =>
        TextManager.Get($"YAMJCS.{name}.DisplayName").Fallback(name);

    private static LocalizedString Tooltip(string name) =>
        TextManager.Get($"YAMJCS.{name}.Tooltip").Fallback(string.Empty);
        
    private static LocalizedString SettingGroupHeader(string key) =>
        TextManager.Get($"YAMJCS.SettingGroup.{key}").Fallback(key);

    private static string AsPercentString(float value) => Math.Round(value * 100f) + "%";
    private static string AsIntegerString(float value) => Math.Round(value).ToString(); //just in case floats get any funny ideas
    
    private static bool IsAllowedToSet(ISetting setting, Barotrauma.Networking.Client? client) {
        return client is null || client.Permissions.HasFlag(Barotrauma.Networking.ClientPermissions.ManageSettings);
    }

    private static void Bind(string name, ISetting setting) {
        settingsService?.RegisterSetting(setting);
        boundSettings[name] = setting;
        settingGroups[^1].Settings.Add(setting); //add to most recently declared category
    }

    private static void RegisterFloat(string name, float defaultValue, float min, float max, float step, Func<float, string>? labelFunc = null) {
        FloatSetting setting = new(name.ToIdentifier(), defaultValue, Label(name)) {
            ToolTip = Tooltip(name),
            ShowInUI = true,
            UseSlider = true,
            StepValue = step,
            Range = new Vector2(min, max),
            SyncMode = SettingSyncMode.ServerAuthority,
            IsAllowedToSet = IsAllowedToSet
        };
        if (labelFunc is not null) { setting.LabelFunc = labelFunc; }
        Bind(name, setting);
    }

    private static void RegisterBool(string name, bool defaultValue) {
        BooleanSetting setting = new(name.ToIdentifier(), defaultValue, Label(name)) {
            ToolTip = Tooltip(name),
            ShowInUI = true,
            SyncMode = SettingSyncMode.ServerAuthority,
            IsAllowedToSet = IsAllowedToSet
        };
        Bind(name, setting);
    }

    #if CLIENT
    private static ColorSetting RegisterColor(string name, Color defaultValue) {
        ColorSetting setting = new(name.ToIdentifier(), defaultValue, Label(name)) {
            ToolTip = Tooltip(name),
            ShowInUI = true,
            SyncMode = SettingSyncMode.NoSync
        };
        Bind(name, setting);
        return setting;
    }

    private static void RegisterKeybind(string name, KeyOrMouse defaultValue) {
        KeybindSetting setting = new(name.ToIdentifier(), defaultValue, Label(name)) {
            ToolTip = Tooltip(name),
            ShowInUI = true,
            SyncMode = SettingSyncMode.NoSync
        };
        Bind(name, setting);
    }
    #endif

    internal static void ReapplyAllXml() { //todo don't refresh everything every time
        ApplyConfigToTalentXml();
        RebuildTalentDescriptions();
        ApplyConfigToAfflictionXml();
        ApplyConfigToItemXml();
    }
    
    internal static void RebuildTalentDescriptions() {
        if (TalentDescriptionSetter is null) {
            YAMJ.Log("TalentPrefab.Description property setter not found");
            return;
        }

        int counter = 0;
        foreach (TalentPrefab talent in TalentPrefab.TalentPrefabs) {
            if (!UsesConfigTokens(talent)) {
                continue;
            }

            // mirrors TalentPrefab's constructor, but with live values substituted 
            LocalizedString description = string.Empty;
            foreach (ContentXElement descriptionElement in talent.ConfigElement.GetChildElements("Description")) {
                TextManager.ConstructDescription(ref description, descriptionElement, ResolveConfigToken);
            }

            description = description
                .Fallback(TextManager.Get($"talentdescription.{talent.Identifier}"))
                .Fallback(string.Empty);

            TalentDescriptionSetter.Invoke(talent, new object[] { description });
            counter++;
        }

        //YAMJ.Log($"Refreshed {counter} talent descriptions from config");
    }
    
    
    internal static void DisposeConfig() {
        boundSettings.Clear();
    }

    
    private static void SetAfflictionField(AfflictionPrefab affliction, string attributeName, float value) {
        FieldInfo? field = typeof(AfflictionPrefab).GetField(attributeName, BindingFlags.Public | BindingFlags.Instance| BindingFlags.IgnoreCase);
        if (field is null || field.FieldType != typeof(float)) {
            YAMJ.Log($"Config override FAILED on affliction '{affliction.Identifier}': no float field named '{attributeName}'.");
            return;
        }
        field.SetValue(affliction, value);
    }
    
    internal static void ApplyConfigToTalentXml() {
        int counter = 0;
        foreach (TalentPrefab talent in TalentPrefab.TalentPrefabs) {
            foreach (XElement element in talent.ConfigElement.Element.Descendants()) {
                XAttribute? configOverride = element.Attribute(ConfigOverrideAttribute);
                if (configOverride is null) { continue; }
                counter += ApplyAttributeBindings(element, configOverride.Value);
            }
        }
        //YAMJ.Log($"Applied config to {counter} talent XML values");
    }
    
    internal static void ApplyConfigToItemXml() {
        foreach (ItemPrefab item in ItemPrefab.Prefabs) {
            foreach (XElement element in item.ConfigElement.Element.Descendants()) {
                XAttribute? configOverride = element.Attribute(ConfigOverrideAttribute);
                if (configOverride is null) { continue; }
                ApplyAttributeBindings(element, configOverride.Value);
            }
        }
    }
    
    private static int ApplyAttributeBindings(XElement element, string bindings, Action<string, float>? onApplied = null) {
        int counter = 0;
        foreach (string binding in bindings.Split(';', StringSplitOptions.RemoveEmptyEntries)) {
            string[] parts = binding.Split('=');
            if (parts.Length != 2) { continue; }

            string attributeName = parts[0].Trim();
            string valueName = parts[1].Trim();

            float? configValue = GetFloat(valueName);
            if (configValue is null) {
                YAMJ.Log($"{ConfigOverrideAttribute} binding '{binding}' has no bound setting, leaving XML default");
                continue;
            }

            // invariant required, the game parses XML floats with InvariantCulture 
            element.SetAttributeValue(attributeName, configValue.Value.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture));
            
            onApplied?.Invoke(attributeName, configValue.Value);
            counter++;
        }
        return counter;
    }
    
    internal static void ApplyConfigToAfflictionXml() {
        if (AfflictionConfigElement is null || AfflictionEffects is null) {
            YAMJ.Log("AfflictionPrefab internals not found, affliction overrides skipped");
            return;
        }

        int counter = 0;
        foreach (AfflictionPrefab affliction in AfflictionPrefab.Prefabs) {
            ContentXElement? configElement = AfflictionConfigElement.GetValue(affliction) as ContentXElement;
            if (configElement is null) { continue; }

            int applied = 0;
            foreach (XElement element in configElement.Element.DescendantsAndSelf()) {
                XAttribute? configOverride = element.Attribute(ConfigOverrideAttribute);
                if (configOverride is null) { continue; }
                Action<string, float>? onRootApplied = element == configElement.Element ? (name, value) => SetAfflictionField(affliction, name, value) : null;
                applied += ApplyAttributeBindings(element, configOverride.Value, onRootApplied);
            }

            if (applied == 0) { continue; }
            RebuildAfflictionEffects(affliction, configElement);
            counter += applied;
        }

        //YAMJ.Log($"Applied config to {counter} affliction XML values");
    }
    
    private static void RebuildAfflictionEffects(AfflictionPrefab affliction, ContentXElement configElement) {
        List<AfflictionPrefab.Effect>? effects = AfflictionEffects?.GetValue(affliction) as List<AfflictionPrefab.Effect>;
        if (effects is null) { return; }

        effects.Clear();
        foreach (ContentXElement subElement in configElement.Elements()) {
            if (subElement.Name.ToString().ToLowerInvariant() != "effect") { continue; }
            effects.Add(new AfflictionPrefab.Effect(subElement, affliction.Name.Value));
        }
    }
    
// Localization 

    // For rebuilding talent descriptions based on config 
    private static bool UsesConfigTokens(TalentPrefab talent) {
        foreach (ContentXElement descriptionElement in talent.ConfigElement.GetChildElements("Description")) {
            foreach (ContentXElement replaceElement in descriptionElement.GetChildElements("Replace")) {
                string? value = replaceElement.GetAttributeString("value", string.Empty);
                if (value is null) { continue; }
                if (value.StartsWith(ConfigTokenPrefix, StringComparison.OrdinalIgnoreCase)) {
                    return true;
                }
            }
        }
        return false;
    }

    // converts <yamjConfig.configName.format> into a string representing the number value 
    private static string ResolveConfigToken(string value) {
        if (!value.StartsWith(ConfigTokenPrefix, StringComparison.OrdinalIgnoreCase)) { return string.Empty; }

        string noPrefix = value.Substring(ConfigTokenPrefix.Length);
        string configName = noPrefix;
        string format = string.Empty;

        int separatorIndex = noPrefix.IndexOf('.');
        if (separatorIndex >= 0) {
            configName = noPrefix.Substring(0, separatorIndex);
            format = noPrefix.Substring(separatorIndex + 1);
        }

        if (!boundSettings.TryGetValue(configName, out ISetting? setting)) {
            YAMJ.Log($"Description token '{value}' has no bound setting, using text default");
            return string.Empty;
        }

        return FormatSetting(setting, format);
    }

    private static string FormatSetting(ISetting setting, string format) {
        if (setting is BaseSetting<float> floatSetting) { return FormatValue(floatSetting.Value, format); }
        if (setting is BaseSetting<int> intSetting) { return FormatValue(intSetting.Value, format); }
        if (setting is BaseSetting<bool> boolSetting) {
            return TextManager.Get(boolSetting.Value ? "yes" : "no").Value;
        }
        if (setting is BaseSetting<string> stringSetting) { return stringSetting.Value; }
        return string.Empty;
    }

    private static string FormatValue(float value, string format) {
        if (format == "percent") { return Math.Round(value * 100f).ToString(); }
        if (format == "percentInverse") { return Math.Round(100f - value * 100f).ToString(); }
        if (format == "int") { return Math.Round(value).ToString(); }
        return value.ToString("0.##");
    }
    
    
// Setting Getters
    private static T? GetStruct<T>(string name) where T : struct, IEquatable<T> {
        if (!boundSettings.TryGetValue(name, out ISetting? setting)) { return null; }
        if (setting is BaseSetting<T> typed) { return typed.Value; }
        return null;
    }

    private static float? GetFloat(string name) => GetStruct<float>(name);
    private static int? GetInt(string name) => GetStruct<int>(name);
    private static bool? GetBool(string name) => GetStruct<bool>(name);

    private static string? GetString(string name) {
        if (!boundSettings.TryGetValue(name, out ISetting? setting)) { return null; }
        if (setting is BaseSetting<string> typed) { return typed.Value; }
        return null;
    }
    
    #if CLIENT
        private static KeyOrMouse? GetKey(string name) => KeybindSetting.Deserialize(GetString(name));
    #endif
}
