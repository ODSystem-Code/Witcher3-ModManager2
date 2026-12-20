using System.IO;
using static WitcherWerkstatt.MainWindow;
using static WitcherWerkstatt.UiText;

namespace WitcherWerkstatt;

// Rules are shipped with the application only after checking both original
// archives, exact versions and the functionality implemented by the files.
// Unknown or ambiguous evidence MUST never produce a finding.
internal record RadarFile(string Path, string Sha256);
internal record RadarVariant(long NexusId, string Version, RadarFile[] Files, string? Name = null);
internal record RadarRule(RadarVariant Left, RadarVariant Right, string German, string English, string Chinese,
    string GermanNote = "", string EnglishNote = "", string ChineseNote = "");
internal record RadarOverlap(string Left, string Right, string Feature, string SourceLeft, string SourceRight, string Note = "", string? InstalledProvider = null)
{
    internal string Description => (InstalledProvider is null ? $"{Left} · {Right} — {Feature}" :
        L("Bereits vorhanden in: ","Already provided by: ","已包含于：") + InstalledProvider + Environment.NewLine +
        L("Gemeinsame Funktion: ","Shared feature: ","共同功能：") + Feature + Environment.NewLine +
        L("Der Hinweis gilt unabhängig davon, ob die Funktion eingeschaltet ist.",
          "This notice applies regardless of whether the feature is switched on.",
          "无论该功能是否启用，均适用此提示。")) +
        (Note.Length == 0 ? "" : Environment.NewLine + Note) +
        $"{Environment.NewLine}{SourceLeft}{Environment.NewLine}{SourceRight}";
}

internal sealed partial class Engine
{
    // Do not add a rule merely because two Nexus descriptions use similar words.
    // Only the specific shared behavior described by each rule is verified.
    // Differences in protection, surrounding features and runtime compatibility
    // are not treated as equivalence.
    private static readonly RadarVariant AgTravel = new(15778,"2.0",
            [
                new("mods/modAlmightyGeralt/content/scripts/local/ag_config.ws","a6207aeb647fbcb9dca4c08d9f433a81fa97ea9ba32def1ab6294d00207b2e53"),
                new("mods/modAlmightyGeralt/content/scripts/local/ag_core.ws","17c0982558b0a65cbc8de87fc7e1cd885621e48af8451bc830ef893570c916af"),
                new("mods/modAlmightyGeralt/content/scripts/local/ag_world.ws","8caeea78125c86969cc330cdeeb4c8ff22043954281fa8abeef5bba3e98d6d37"),
                new("bin/config/r4game/user_config_matrix/pc/AlmightyGeralt.xml","9cc808f77abd171963265d977494346ed06cb27b1ed42c2fff23c666f3947b46")
            ],"Almighty Geralt");
    private static readonly RadarVariant AgMapIcons = AgTravel with
    {
        Files = [..AgTravel.Files,
            new("mods/modAlmightyGeralt/content/scripts/local/qol/revealMapIcons.ws","8972cc97861cb940cbd528d2cadcdb89a5e60b38c9e965eaf9396aa51e91938e")]
    };
    private static readonly RadarVariant AgMarker = AgTravel with
    {
        Files = [..AgTravel.Files,
            new("mods/modAlmightyGeralt/content/scripts/local/ag_progress.ws","acda9b2361771f8549bc48f61539497d25db83fae525bec5df52984b0141b61e")]
    };
    private static readonly RadarVariant FastTravelNg = new(14369,"1.0.2",
            [
                new("mods/modFastTravelAnywhereNG/content/scripts/local/fast_travel_anywhere/fta_main.ws","3f5c79035b4dc641602e130af939873778ff444558161f7a14d556473c7bf07d"),
                new("mods/modFastTravelAnywhereNG/content/info.json","ebd347a624cc98894defb2aa5c87ad6553a767bd9b896bcd44464801880e24e0")
            ],"Fast Travel Anywhere NG");
    private static readonly RadarVariant Aqm = new(13087,"1.12.0",
    [
        new("mods/modAllQuestMarkersOnMapRemaster/content/scripts/local/AllQuestMarkersOnMapRemaster.ws","58165e8b9f1af315db56fd75d3358a49b0ea32b143fbc15d7cc226843f6d730b"),
        new("bin/config/r4game/user_config_matrix/pc/AllQuestMarkersOnMapRemaster.xml","9ecc522436921bb3860e5a47990cbe1985f720cc7d7d924f2efeefb5b1deee28")
    ],"All Quest Markers on Map Remaster");

    private static readonly RadarVariant AgCharacter = AgTravel with
    {
        Files = [..AgTravel.Files,
            new("mods/modAlmightyGeralt/content/scripts/local/ag_character.ws","1698d91e385736ddaf2ab543ffcb108021823dd54866db59f793f4758913f2e2")]
    };
    private static readonly RadarVariant NoFall = new(8621,"2.1.1",
    [
        new("mods/modno_fall_damage/content/scripts/annotation/noFallDamage.ws","8fe80c6847dcbc7db42ca9842b54cab6ac5296df3f8347f2883bb258ec15f12f"),
        new("mods/modno_fall_damage/content/info.json","8701616f82a50ba59b8e6a4809aff4f0af5458925709c0201bcbe6936a1cd069")
    ],"PERFECT No Fall Damage");
    private static readonly RadarVariant CheatHealth = new(13153,"1.1",
    [
        new("mods/modGeraltCheats/content/scripts/local/cheatHealth.ws","3092035c04a32eca56eb2a1b7fde4fa315efb9a71e999578497a71d94ecfa4e5")
    ],"Geralt Cheats");
    private static readonly RadarVariant CheatStamina = new(13153,"1.1",
    [
        new("mods/modGeraltCheats/content/scripts/local/cheatStamina.ws","0eb6b828c053f570e009e0ba2c6c247244eb8ab0abccc53e6ebdcf1bbdaa7b4f")
    ],"Geralt Cheats");
    private static readonly RadarVariant CheatToxicity = new(13153,"1.1",
    [
        new("mods/modGeraltCheats/content/scripts/local/cheatToxicity.ws","0f6b7e2d46ac5d1a5cdf0d42ba72ee82de9f21a852b895086ad20ab31e99d63e")
    ],"Geralt Cheats");
    private static readonly RadarVariant HealthRegen = new(15637,"1",
    [
        new("Mods/modHealthRegen/content/scripts/local/modHealthRegen.ws","6410dfe9c3393803d6db20f904553618c187ebe836e7f4f3be7b414ef70a8a12"),
        new("bin/config/r4game/user_config_matrix/pc/modHealthRegen.xml","c9b8485b06d64ad6c2e9507146f07389450b7de02ac18730901f77956ab00d73")
    ],"Custom Health Regenaration");
    private static readonly RadarVariant HorseStamina = new(13303,"1.1.0",
    [
        new("mods/modInfiniteHorseStamina/content/scripts/local/modInfiniteHorseStamina.ws","2fd0b86d561cee79eb3670b1d486a95fa78324296c6eb43c6d379b0099f44bea"),
        new("bin/config/r4game/user_config_matrix/pc/modInfiniteHorseStamina.xml","d2fab8b764ad888da555265a26507fa7c468a3721c2540011c18380734ecbf0f"),
        new("bin/config/base/modInfiniteHorseStamina.ini","1a24d3fd6086c487ee4cd82695c37174092be8deb6c16e912798a5568d9683a2")
    ],"Infinite Horse Stamina");
    private static readonly RadarVariant GodFall = new(7249,"V54",
    [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
        new("mods/modGodMode/content/scripts/game/explorations/exploration_movement_system/exploration_substates/explorationStateLand.ws","7d46e9d52169621c3dc5958c9b4035dcb013473f28108ca550ea4f069382f6cd")
    ],"God Mode – Play How You Want To");
    private static readonly RadarVariant GodStamina = new(7249,"V54",
    [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
        new("mods/modGodMode/content/scripts/game/gameplay/ability/PlayerAbilityManager.ws","9c55a0384b2c801694b5868f77716f6093e5147e6d659e0935a6037613c07540")
    ],"God Mode – Play How You Want To");
    private static readonly RadarVariant GodHealth = new(7249,"V54",
    [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
        new("mods/modGodMode/content/scripts/game/gameplay/ability/PlayerAbilityManager.ws","9c55a0384b2c801694b5868f77716f6093e5147e6d659e0935a6037613c07540"),
        new("mods/modGodMode/content/scripts/game/gameplay/damage/damageManagerProcessor.ws","edd4bf81e321a352e05f9ea08ade709b24a52ed4b67998ad3e58975d41477c1b"),
        new("mods/modGodMode/content/scripts/game/player/player.ws","1ec71984cc4293d3e12606b38655a87e94a2abcf2384061eb77b0fb9431620de")
    ],"God Mode – Play How You Want To");
    private static readonly RadarVariant GodToxicity = new(7249,"V54",
    [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
        new("mods/modGodMode/content/scripts/game/gameplay/ability/PlayerAbilityManager.ws","9c55a0384b2c801694b5868f77716f6093e5147e6d659e0935a6037613c07540"),
        new("mods/modGodMode/content/scripts/game/gameplay/effects/effects/drain/toxicity.ws","b8276efe440770e9dbae2c7c52d3e904ac30ce0ccf7a403c0be62f260334355e"),
        new("mods/modGodMode/content/scripts/game/player/playerWitcher.ws","da587c3ba8207a0c081ebb11735a5d76cfca87db110521d770e861dcdc3617b3")
    ],"God Mode – Play How You Want To");
    private static readonly RadarVariant GodAir = new(7249,"V54",
    [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
        new("mods/modGodMode/content/scripts/game/gameplay/effects/effects/drain/airDrain.ws","f6dfcd618bbd3f9e1f398d0b47c97e2c5b67add5c5f94d533611934ee3428e15"),
        new("mods/modGodMode/content/scripts/game/gameplay/effects/effects/drain/airDrainDiving.ws","4b7ccc7530c28fec9f0f8a1d440284f42cf7349c4e1766b9d15fa0f756129af4")
    ],"God Mode – Play How You Want To");

    private static readonly RadarVariant AgLoot = AgTravel with
    {
        Files = [..AgTravel.Files,
            new("mods/modAlmightyGeralt/content/scripts/local/qol/autoLoot.ws","58172ba2c68255093e48dfe74637cd0119f59ae5a0e21be46227e6e578f74b76"),
            new("mods/modAlmightyGeralt/content/scripts/local/qol/lootTune.ws","9deb45368b17b5099d25e4d312b322b9f5d24307f5b243f37a4c36ac52bfa8d1")]
    };
    private static readonly RadarVariant AgItems = AgTravel with
    {
        Files = [..AgTravel.Files,
            new("mods/modAlmightyGeralt/content/scripts/local/ag_items.ws","2d4fe871dad2fe4126dfe9cbf03b71227a322eb57ca5e49ee8d48a2f90e6574c"),
            new("mods/modAlmightyGeralt/content/scripts/local/ag_progress.ws","acda9b2361771f8549bc48f61539497d25db83fae525bec5df52984b0141b61e")]
    };
    private static readonly RadarVariant SeamlessLoot = new(13081,"1.1.1",
    [
        new("mods/modSeamlessAutoLoot/content/scripts/local/SeamlessAutoLoot/sal_config.ws","53cf79e8e12a94143af440988e93292d440b16342a3685dad5bb70ee5b2e71f7"),
        new("mods/modSeamlessAutoLoot/content/scripts/local/SeamlessAutoLoot/sal_console.ws","095b273147f015a7e424ddc71982f3752ade12bc7344a54a720321a2c8e3fac6"),
        new("mods/modSeamlessAutoLoot/content/scripts/local/SeamlessAutoLoot/sal_core.ws","0fdcf484499986f56a625584ecd9f9a881a029f53472c3ba728308ff881fb547"),
        new("mods/modSeamlessAutoLoot/content/scripts/local/SeamlessAutoLoot/sal_feed.ws","4d8614285b7a149de6fc997dd54a0744814da728352bb14770e0a8007307e384"),
        new("mods/modSeamlessAutoLoot/content/scripts/local/SeamlessAutoLoot/sal_hooks.ws","38e76a3bffa80a7698ef273d47ed626044eb9ceee0b26b85cf27873ae31a6fd8"),
        new("mods/modSeamlessAutoLoot/content/scripts/local/SeamlessAutoLoot/sal_i18n.ws","011bd335070b2d2a2c1302488ef5007857e090d8ca60be0b8ccc73226c3f0072"),
        new("mods/modSeamlessAutoLoot/content/scripts/local/SeamlessAutoLoot/sal_menu.ws","9fa5a62d4fe711e55f55c468bea46ee69fe196c00cb162e3b6e1bce4b140fdbc"),
        new("mods/modSeamlessAutoLoot/content/scripts/local/SeamlessAutoLoot/sal_notify.ws","49e7d15a2d689ff361defc835e492dff6184b261251467acd4d64db02917c4ce"),
        new("mods/modSeamlessAutoLoot/content/scripts/local/SeamlessAutoLoot/sal_pages.ws","15070c6df24cdf67f139a16e534455f0eba55ff060f70a857a8343eea139fdcb"),
        new("mods/modSeamlessAutoLoot/content/scripts/local/SeamlessAutoLoot/sal_rules.ws","bfa8c6a5a068a90da9102171e2093c756c648dbc856bd194bf71276d0d7f7368"),
        new("mods/modSeamlessAutoLoot/content/scripts/local/SeamlessAutoLoot/sal_settings.ws","f4bc64359ecf998aa3a53fbd6eb7866c3ec6725166726af51c6050ef79bd41b9"),
        new("mods/modSeamlessAutoLoot/content/scripts/local/SeamlessAutoLoot/sal_types.ws","54c1c16e46359f88c39014e106c80f7de0faad8d0b536eb8efea9ae9fb1a0c02"),
        new("bin/config/r4game/user_config_matrix/pc/SeamlessAutoLoot.xml","162a70861e1f70b5cb2c89bcb75cd9cf47afdd8921344de18ec9d1c7f3066284")
    ],"Seamless AutoLoot Remastered");
    private static readonly RadarVariant HerbLoot = new(13228,"1.4.0",
    [
        new("mods/modAutoLootHerbs/content/scripts/local/modAutoLootHerbs.ws","8d2b468ec33c237b6a49db13aac795cee02902ea19204dbdfd83fee359977237"),
        new("mods/modAutoLootHerbs/content/scripts/game/gameplay/containers/herb.ws","90b5f13f15f87d8043a15ded248ddfe839583458f87a24bd9a21b76c9dcdc5f9"),
        new("mods/modAutoLootHerbs/content/scripts/game/gameplay/containers/refillableContainer.ws","a4c634ce28449a0ef73e82b5b5a48345ca68f37c1bf7cfd2158356260592c238"),
        new("bin/config/r4game/user_config_matrix/pc/modAutoLootHerbs.xml","a8d00eacdddc4d9dc792e27f450939680e71eb516a56f1000ff184990916c091"),
        new("bin/config/base/modAutoLootHerbs.ini","43c1588dcbeead570af9a6629975568f8598783d494336b5c77d47af8c1ff350")
    ],"Auto Loot Herbs Remastered");
    private static readonly RadarVariant NoWeight = new(14287,"1",
    [
        new("mods/modNoWeightLimit/content/scripts/local/noWeightLimit.ws","aceae2a510211268bc9b2f6a77f994cd437d0dd29cf606db006f588a95e4f5a4")
    ],"No Inventory Weight Limit");
    private static readonly RadarVariant StashAccess = new(14825,"1",
    [
        new("mods/modStashFromGlossary/content/scripts/local/modStashFromGlossary.ws","6a1104132722ec6c92e6cfef1fd9798218a926acb2d11d778e9914af331a7216")
    ],"Quick Access Stash");
    private static readonly RadarVariant QolWeight = new(13987,"1",
    [
        new("mods/modWitchersQualityOfLife/content/scripts/local/qol_settings.ws","532e7c0ae73ae306e1b1c7a76d330ba6b17337993382febb34d52b7a61d31c9b"),
        new("bin/config/r4game/user_config_matrix/pc/modWitchersQualityOfLife.xml","bff2a98a2e38b6684af9322aa85ca1f0044cf4fab0aded62fb92afb90a6c616c"),
        new("mods/modWitchersQualityOfLife/content/scripts/local/qol_carryWeight.ws","dfc0dfd0dd716b096a3e956b75d10f0a1ddccb7997f235d2aa3c0cc04a8e1d36")
    ],"Witcher's Quality of Life");
    private static readonly RadarVariant QolEquip = new(13987,"1",
    [
        new("mods/modWitchersQualityOfLife/content/scripts/local/qol_settings.ws","532e7c0ae73ae306e1b1c7a76d330ba6b17337993382febb34d52b7a61d31c9b"),
        new("bin/config/r4game/user_config_matrix/pc/modWitchersQualityOfLife.xml","bff2a98a2e38b6684af9322aa85ca1f0044cf4fab0aded62fb92afb90a6c616c"),
        new("mods/modWitchersQualityOfLife/content/scripts/local/qol_equipAnyLevel.ws","4de9202da34269b87545cdc04e2474007eb45b4911177a248d6976c46dd26a36")
    ],"Witcher's Quality of Life");
    private static readonly RadarVariant QolFall = new(13987,"1",
    [
        new("mods/modWitchersQualityOfLife/content/scripts/local/qol_settings.ws","532e7c0ae73ae306e1b1c7a76d330ba6b17337993382febb34d52b7a61d31c9b"),
        new("bin/config/r4game/user_config_matrix/pc/modWitchersQualityOfLife.xml","bff2a98a2e38b6684af9322aa85ca1f0044cf4fab0aded62fb92afb90a6c616c"),
        new("mods/modWitchersQualityOfLife/content/scripts/local/qol_fallDamage.ws","5d6fd32de8adbd2787a8c62b5514b8786ea97ea4df8f1539d034b091b70573c9")
    ],"Witcher's Quality of Life");
    private static readonly RadarVariant QolTravel = new(13987,"1",
    [
        new("mods/modWitchersQualityOfLife/content/scripts/local/qol_settings.ws","532e7c0ae73ae306e1b1c7a76d330ba6b17337993382febb34d52b7a61d31c9b"),
        new("bin/config/r4game/user_config_matrix/pc/modWitchersQualityOfLife.xml","bff2a98a2e38b6684af9322aa85ca1f0044cf4fab0aded62fb92afb90a6c616c"),
        new("mods/modWitchersQualityOfLife/content/scripts/local/qol_fastTravel.ws","336a597502dfac089acb6276a7ce4625e46ec8456f621a5a91909f8d9685f357")
    ],"Witcher's Quality of Life");
    private static readonly RadarVariant QolToxicityDamage = new(13987,"1",
    [
        new("mods/modWitchersQualityOfLife/content/scripts/local/qol_settings.ws","532e7c0ae73ae306e1b1c7a76d330ba6b17337993382febb34d52b7a61d31c9b"),
        new("bin/config/r4game/user_config_matrix/pc/modWitchersQualityOfLife.xml","bff2a98a2e38b6684af9322aa85ca1f0044cf4fab0aded62fb92afb90a6c616c"),
        new("mods/modWitchersQualityOfLife/content/scripts/local/qol_toxicity.ws","367405096b4365a1e5ba55a692907bfdea9f29c7751e3963f13ff008563d53c1")
    ],"Witcher's Quality of Life");
    private static readonly RadarVariant GodEquip = new(7249,"V54",
    [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
        new("mods/modGodMode/content/scripts/game/player/r4Player.ws","57f506a5ce06843d7fcbabf88eac51e06331fe02b8cb3055a6aee504a73eab61")
    ],"God Mode – Play How You Want To");
    private static readonly RadarVariant GodTravel = new(7249,"V54",
    [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
        new("mods/modGodMode/content/scripts/game/gui/menus/mapMenu.ws","a15e46667fe133c25957c2fa70e42bee9f825d323a56ffa2051399d88f973f52")
    ],"God Mode – Play How You Want To");

    // Cooked scripts: the exact binary and its matching menu/metadata were
    // inspected instruction by instruction, not inferred from setting labels.
    private static readonly RadarVariant AutoTakeAll = new(8921,"5.0.2",
    [
        new("mods/modAutoTakeAll/content/precompiled.rsblob","ecac56951ee6ff9d75f24371a6df6d95b3105094eaf80eb055d0201f543c6005"),
        new("mods/modAutoTakeAll/content/info.json","7efebe98588582f081ac88e2beeb4cfc13782a9daae7e52011cabfae6bb62a92"),
        new("mods/modAutoTakeAll/content/metadata.store","d8dfed4df9b3dc54d4fadb226c2e9c0023c628aa477d874d53c4812f1333d147"),
        new("bin/config/r4game/user_config_matrix/pc/modAutoTakeAll.xml","583a38808c819745b46a10fb3597da2adad0b831a78f2f462397ceab3ede7e91")
    ],"Auto Take All – Remastered");

    private static readonly RadarVariant GodPotion = GodFall with
    {
        Files = [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
       
            new("mods/modGodMode/content/scripts/game/player/playerWitcher.ws","da587c3ba8207a0c081ebb11735a5d76cfca87db110521d770e861dcdc3617b3")]
    };
    private static readonly RadarVariant GodBomb = GodFall with
    {
        Files = [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
       
            new("mods/modGodMode/content/scripts/game/gameplay/items/throwables/petards/petard.ws","b8bd9c9ae0395d21983664e1551ec158429059a8b2ccaa66fe9bffe5b754a0a2")]
    };
    private static readonly RadarVariant GodOil = GodFall with
    {
        Files = [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
       
            new("mods/modGodMode/content/scripts/game/player/r4Player.ws","57f506a5ce06843d7fcbabf88eac51e06331fe02b8cb3055a6aee504a73eab61")]
    };
    private static readonly RadarVariant GodBolt = GodFall with
    {
        Files = [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
       
            new("mods/modGodMode/content/scripts/game/projectile/playerBoltProjectile.ws","9361c2ff9cdb0df286b8146af4ae4cf3461051260e9e105c7bac22ce190d0ae3")]
    };
    private static readonly RadarVariant GodReload = GodFall with
    {
        Files = [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
       
            new("mods/modGodMode/content/scripts/game/gameplay/items/rangedWeapons/rangedWeapon.ws","03c132eab369c5374ac2a0091ca7990884ea7e144ee7295166815f672bd76a73")]
    };
    private static readonly RadarVariant GodCraft = GodFall with
    {
        Files = [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
       
            new("mods/modGodMode/content/scripts/game/gameplay/crafting/craftingManager.ws","f33144ae3c7e01335bb5dfe55605d10afa2cda9f14a43fd23c31aa168007f638")]
    };
    private static readonly RadarVariant GodAlchemy = GodFall with
    {
        Files = [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
       
            new("mods/modGodMode/content/scripts/game/gameplay/alchemy/alchemyManager.ws","ebbdf203b189fd2b106a4da44afbd6db18cf835bc09ddd86c70d0609e5a75a17")]
    };
    private static readonly RadarVariant GodBlacksmith = GodFall with
    {
        Files = [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
       
            new("mods/modGodMode/content/scripts/game/gui/menus/blacksmithMenu.ws","a4af9894b201c33a0bcce1f1e205e885d42b630acdc717e62d8a0de26b060b37")]
    };
    private static readonly RadarVariant GodMerchantMoney = GodFall with
    {
        Files = [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
            new("mods/modGodMode/content/scripts/game/npc/merchantNPC.ws","75da6c1853cb437c5e4b0acb0eb531ab28fe3bdb666df031cb4fe7f884daef4b")]
    };
    private static readonly RadarVariant GodMerchantPrices = GodFall with
    {
        Files = [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
            new("mods/modGodMode/content/scripts/game/components/inventoryComponent.ws","93aeb608934790fff7dbc1c22f5159fe57c6a768d8d405c45b6d9fff605e44d3"),
            new("mods/modGodMode/content/scripts/game/gui/_old/components/guiShopInventoryComponent.ws","6d3f4a00cb0f5fe4af4459d2c9182142898313d9876452107162e97d05330850")]
    };
    private static readonly RadarVariant GodDismantle = GodFall with
    {
        Files = [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
            new("mods/modGodMode/content/scripts/game/gui/menus/blacksmithMenu.ws","a4af9894b201c33a0bcce1f1e205e885d42b630acdc717e62d8a0de26b060b37"),
            new("mods/modGodMode/content/scripts/game/gui/_old/components/guiDisassembleInventoryComponent.ws","eb1244e249417aceff78414955d74d48348a2b9cd005b89cfc7c640f9dfacc21")]
    };
    private static readonly RadarVariant GodAddSockets = GodFall with
    {
        Files = [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
            new("mods/modGodMode/content/scripts/game/gui/menus/blacksmithMenu.ws","a4af9894b201c33a0bcce1f1e205e885d42b630acdc717e62d8a0de26b060b37"),
            new("mods/modGodMode/content/scripts/game/gui/_old/components/guiAddSocketsInventoryComponent.ws","a4e5419560beaec1c406f1a0eed42344d168aa0acecbc329f3f7291e2db5ef2d")]
    };
    private static readonly RadarVariant GodRuneRemoval = GodFall with
    {
        Files = [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
            new("mods/modGodMode/content/scripts/game/gui/menus/blacksmithMenu.ws","a4af9894b201c33a0bcce1f1e205e885d42b630acdc717e62d8a0de26b060b37"),
            new("mods/modGodMode/content/scripts/game/gui/_old/components/guiSocketsInventoryComponent.ws","077bcdc94231ae95b6424cb1e4124d330962ef792d7aed38e89d0ed68da3c7a8")]
    };
    private static readonly RadarVariant AgCraft = AgTravel with
    {
        Files = [..AgTravel.Files,
            new("mods/modAlmightyGeralt/content/scripts/local/ag_crafttrade.ws","d40e0a33c2af45866d219430383f638ebffa197243ec2e099e23cdccf68726d6")]
    };
    private static readonly RadarVariant AgReload = AgTravel with
    {
        Files = [..AgTravel.Files,
            new("mods/modAlmightyGeralt/content/scripts/local/ag_combat.ws","4f00489e497200fd8bf556d70249cc79183a5686a0d8b85a0c1f2450b1ddcc04")]
    };
    private static readonly RadarVariant CheatItems = new(13153,"1.1",
    [new("mods/modGeraltCheats/content/scripts/local/cheatItems.ws","6a24e732b438dbc79c85b0ca2223d0d73d2c9c1f3d4e048a7b468cdf646a72fc")],"Geralt Cheats");

    private static readonly RadarVariant MerchantPrices = new(15188,"1.3",
    [
        new("Mods/modMerchantPrices/content/scripts/local/merchantPrices.ws","a0bf56ca9ec7edb7ca84aa2171d536bfe83379fb40d47a4c527ec785bdf5ed62"),
        new("Mods/modMerchantPrices/content/scripts/game/gui/_old/components/guiShopInventoryComponent.ws","98e80c86710a7a32931fe00a766dce8bbe33f2e6e42fd3a3ed9b1eede08149aa"),
        new("bin/config/r4game/user_config_matrix/pc/modMerchantPrices.xml","43d9ea336cf9668d8ac489498e121edacf394f33e4c89134a5ac71805aef7dca")
    ],"Customizable Merchant Prices");
    private static readonly RadarVariant RichMerchants = new(8212,"1.52",
    [
        new("mods/modRicherMerchants/content/scripts/game/components/inventoryComponent.ws","52c0f46c4ea07a83674d53999cf328b18af32adfcef41c561ffe27edf1ee9592")
    ],"Moderately Rich Merchants");
    private static readonly RadarVariant AutoSellJunk = new(10940,"2.0.1",
    [
        new("mods/modAutoSellJunk/content/precompiled.rsblob","1c3add38624e417abf6aa8be72afa8515061d7a2b0e4c216116bc097ddb3e1d4"),
        new("mods/modAutoSellJunk/content/info.json","eb7866cd4f492987aa4bdb53dc251ec32a0cf73ee6e8f326dea22c12888c6e61"),
        new("bin/config/r4game/user_config_matrix/pc/modAutoSellJunk.xml","43ee1750c1460fdf6ba76c4f0311b9d78dae5d11ecb663434b9b77c68cbb5a16")
    ],"Auto Sell Junk – Remastered");
    private static readonly RadarVariant AgSellJunk = AgTravel with
    {
        Files = [..AgTravel.Files,
        new("mods/modAlmightyGeralt/content/scripts/local/qol/sellJunk.ws","98fac2fb9b3d93f27f6d27f57bba35a7bdc22da9658f01990fe22b2c53925940")]
    };
    private static readonly RadarVariant FreeDismantle = new(15763,"1.0",
    [
        new("bin/config/r4game/user_config_matrix/pc/FreeMerchantServices.xml","daf19370445ae1a2ab9e74ca9e50f7aebf176c03a0804d26c91ed9fd954108ba"),
        new("mods/modFreeMerchantServices/content/scripts/local/FreeDismantling_Anno.ws","e49d316752fecc52467431a2b34949213d45a2d99db0652b6117bc14e7e4b7de")
    ],"Totally Free Merchant Services");
    private static readonly RadarVariant FreeSockets = new(15763,"1.0",
    [
        new("bin/config/r4game/user_config_matrix/pc/FreeMerchantServices.xml","daf19370445ae1a2ab9e74ca9e50f7aebf176c03a0804d26c91ed9fd954108ba"),
        new("mods/modFreeMerchantServices/content/scripts/local/FreeAddSockets_Anno.ws","01f84503e5f7d31ad8fda0b50e14f32f2ddafb539b0014a4b463d07c6de21ce2")
    ],"Totally Free Merchant Services");
    private static readonly RadarVariant FreeRemoval = new(15763,"1.0",
    [
        new("bin/config/r4game/user_config_matrix/pc/FreeMerchantServices.xml","daf19370445ae1a2ab9e74ca9e50f7aebf176c03a0804d26c91ed9fd954108ba"),
        new("mods/modFreeMerchantServices/content/scripts/local/FreeUpgradeRemoval_Anno.ws","2d6e3207f88704ca7fc3cc63a73efafa34b9176baf13df8c2768fe4f214a82d8")
    ],"Totally Free Merchant Services");
    private static readonly RadarVariant FreeRepair = new(15763,"1.0",
    [
        new("bin/config/r4game/user_config_matrix/pc/FreeMerchantServices.xml","daf19370445ae1a2ab9e74ca9e50f7aebf176c03a0804d26c91ed9fd954108ba"),
        new("mods/modFreeMerchantServices/content/scripts/local/FreeRepairs_Anno.ws","a2d797b0106849e5101335c7cc1171839502ce9716d3e4a2ab7161937a74bae6")
    ],"Totally Free Merchant Services");
    private static readonly RadarVariant GodFunds = GodMerchantMoney with
    {
        Files = [..GodMerchantMoney.Files,
            new("mods/modGodMode/content/scripts/game/components/inventoryComponent.ws","93aeb608934790fff7dbc1c22f5159fe57c6a768d8d405c45b6d9fff605e44d3")]
    };

    private static readonly RadarVariant AgAutoLevel = AgItems with
    {
        Files = [..AgItems.Files,
            new("mods/modAlmightyGeralt/content/scripts/local/qol/autoLevelGear.ws","a905fde77ac5a9207e07ae75805bae3fbd3a1c778319f70e9a65e7de19c9830b")]
    };
    private static readonly RadarVariant LevelingGear = new(13046,"1.0.29",
    [
        new("bin/config/r4game/user_config_matrix/pc/modLevelingGear.xml","3484adc232986f3f1ade7e9334ec58748ff8a44cc5e590537c186e044c56f7a8"),
        new("mods/modLevelingGear/content/scripts/local/modLevelingGearConfig.ws","2b647e78fe46d83ea78deb23cabd3558e1a195a89e772a9fa30c697de6ab95b4"),
        new("mods/modLevelingGear/content/scripts/local/modLevelingGearHooks.ws","015f4ec8d50732f23b7c29732984461d7eaff49d3d1bb77b8946088065a93980"),
        new("mods/modLevelingGear/content/scripts/local/modLevelingGearManager.ws","4e508fba13b0d7e489cd88e37adec44300b31b123711b3312fa5d1d9ca6346de"),
        new("mods/modLevelingGear/content/scripts/local/modLevelingGearLocalization.ws","35204bd659fd88d84902b64ee04c0ba4aaae0d1ad537e22c889d5e43174d3287")
    ],"Leveling Gear");
    private static readonly RadarVariant NoLevelRequirements = new(13138,"1.0.1",
    [
        new("mods/modNoLevelRequirements/content/scripts/game/player/r4Player.ws","3ff9d7e66da25106cf83934f9cbfa9c3a163e82f32b20cb91e9b960ede777385"),
        new("mods/modNoLevelRequirements/content/scripts/game/gui/_old/components/guiBaseInventoryComponent.ws","0b06a4565ff26a0c6bacce5c6a401fbcf73f442ef55c739978823f943f66164e")
    ],"No Level Requirements – Remastered");
    private static readonly RadarVariant DurabilityControl = new(13824,"5.1",
    [
        new("bin/config/r4game/user_config_matrix/pc/modDurabilityControl.xml","2081aa82d35302135bcb12e4b36f27f603037253f21b5235f1af23dae4ee46f8"),
        new("Mods/modDurabilityControl/content/scripts/local/durabilityControl/durabilityControl.ws","a6c25d147c0ca2d6ab4b798c375ac0cbc06f476737e73746037c1e26155aa7b3")
    ],"Durability Control");
    private static readonly RadarVariant UnbreakableGear = new(13200,"1.3",
    [
        new("mods/modUnbreakableWeaponsAndArmors/content/scripts/game/components/inventoryComponent.ws","dad3bce5f670fc14a5c7f3a5825b2f8bc826adb516e7d190d79783d1a1eb003d"),
        new("mods/modUnbreakableWeaponsAndArmors/content/scripts/game/player/r4Player.ws","fe5779d736dfbaafee5deb4b9086543e2d172bccf9d765af0aaefe5f8c407dc4")
    ],"Unbreakable Weapons and Armor for Remastered");
    private static readonly RadarVariant QolUnbreakable = new(13987,"1",
    [
        new("mods/modWitchersQualityOfLife/content/scripts/local/qol_settings.ws","532e7c0ae73ae306e1b1c7a76d330ba6b17337993382febb34d52b7a61d31c9b"),
        new("bin/config/r4game/user_config_matrix/pc/modWitchersQualityOfLife.xml","bff2a98a2e38b6684af9322aa85ca1f0044cf4fab0aded62fb92afb90a6c616c"),
        new("mods/modWitchersQualityOfLife/content/scripts/local/qol_unbreakable.ws","ada3d479d595bdb8fdc4413b95c22e3bd53b6ca0596b56fd0d5de79fd33762d8")
    ],"Witcher's Quality of Life");

    private static readonly RadarVariant AgCombat15 = AgTravel with
    {
        Files = [..AgTravel.Files,
            new("mods/modAlmightyGeralt/content/scripts/local/ag_combat.ws","4f00489e497200fd8bf556d70249cc79183a5686a0d8b85a0c1f2450b1ddcc04")]
    };
    private static readonly RadarVariant AgSignIntensity = AgTravel with
    {
        Files = [..AgTravel.Files,
            new("mods/modAlmightyGeralt/content/scripts/local/ag_signs.ws","0e26ca65758a4a110b5a705693a3de8b52720c95580b309c138a96c73c2cf4c9")]
    };
    private static readonly RadarVariant AgSignPower15 = AgTravel with
    {
        Files = [..AgTravel.Files,
            new("mods/modAlmightyGeralt/content/scripts/local/qol/signPower.ws","2f7383a5f396204fa9f8d7fab88111bed6b7015da5445a11aa6baac3a0bbe266")]
    };
    private static readonly RadarVariant AgAutoQuen = AgTravel with
    {
        Files = [..AgTravel.Files,
            new("mods/modAlmightyGeralt/content/scripts/local/qol/autoSigns.ws","ff752e7a22e9a8455affbe243acf1e4c9174f5b220ffca3ef1699ef13ec47a2d"),
            new("mods/modAlmightyGeralt/content/scripts/local/qol/smartOils.ws","049c60a2940462f9c543805580fe0675cfd775a8adb52d0eeab23a284ee35491")]
    };
    private static readonly RadarVariant GodQuenDuration = new(7249,"V54",
    [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
        new("mods/modGodMode/content/scripts/game/gameplay/items/spells/quenEntity.ws","76ae9e37a68dda5ae0384d10a7475d0252d104b5667dec70adf23bee431b09e1")
    ],"God Mode – Play How You Want To");
    private static readonly RadarVariant KeepBuffs8811 = new(8811,"3.2",
    [
        new("mods/modKeepBuffsThroughMeditationRemastered/content/scripts/local/KeepBuffsThroughMeditation_Anno.ws","285ee3a48a2d4e0bb57e215f9f674a11dcea89729226a60df8e34bd09cf20d77")
    ],"Keep Buffs Through Meditation Remastered");
    private static readonly RadarVariant KeepBuffs13010 = new(13010,"2.0",
    [
        new("bin/config/r4game/user_config_matrix/pc/modKeepBuffsThroughMeditation.xml","d1ec657c566210356a75fa9545236b9cb455c3a52db43c43a52b1e30cb361189"),
        new("mods/modKeepBuffsThroughMeditation/content/scripts/local/KeepBuffsThroughMeditation.ws","a9b9a749b6073f07a457a116da252b2cbb86d7fb0551e6c8837b25117a9c3b4f")
    ],"Keep Buffs Through Meditation V2 (All-In-One)");
    private static readonly RadarVariant StrData = new(13638,"1.10.0",
    [
        new("bin/config/r4game/user_config_matrix/pc/SignsTweaksRemaster.xml","d47368c98734a279f258655084c4003bafe08b9069721b6ae54d77a45df74c60"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/SignsTweaksRemaster.ws","ec8a1edb6482fdc0652eb15870d4d198eed56dc7186f08344286a596b37fe0cc"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/STR_Tick.ws","126b6942bd50e41b07d9c856bc487b0239d0f0f30a8c533d3369a2c54ad2d023"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/STR_Data.ws","6b5c792ae7cf631c89aac05ba621e738f0155679e485363ea69b1613aa80deeb")
    ],"Signs Tweaks Remaster");
    private static readonly RadarVariant StrYrden = new(13638,"1.10.0",
    [
        new("bin/config/r4game/user_config_matrix/pc/SignsTweaksRemaster.xml","d47368c98734a279f258655084c4003bafe08b9069721b6ae54d77a45df74c60"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/SignsTweaksRemaster.ws","ec8a1edb6482fdc0652eb15870d4d198eed56dc7186f08344286a596b37fe0cc"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/STR_Tick.ws","126b6942bd50e41b07d9c856bc487b0239d0f0f30a8c533d3369a2c54ad2d023"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/STR_Data.ws","6b5c792ae7cf631c89aac05ba621e738f0155679e485363ea69b1613aa80deeb"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/STR_Yrden.ws","72e2fbc29bd0565f56d244d0f2967ee7c6f6bcfe71849a24ba44f6f55e103bea")
    ],"Signs Tweaks Remaster");
    private static readonly RadarVariant StrAxii = new(13638,"1.10.0",
    [
        new("bin/config/r4game/user_config_matrix/pc/SignsTweaksRemaster.xml","d47368c98734a279f258655084c4003bafe08b9069721b6ae54d77a45df74c60"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/SignsTweaksRemaster.ws","ec8a1edb6482fdc0652eb15870d4d198eed56dc7186f08344286a596b37fe0cc"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/STR_Tick.ws","126b6942bd50e41b07d9c856bc487b0239d0f0f30a8c533d3369a2c54ad2d023"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/STR_Axii.ws","8cbd07c137f7f2c18e7b5de8fbf66da2ff1e6f6abd4f2f270ce0cc226831e979")
    ],"Signs Tweaks Remaster");
    private static readonly RadarVariant StrDiminish = new(13638,"1.10.0",
    [
        new("bin/config/r4game/user_config_matrix/pc/SignsTweaksRemaster.xml","d47368c98734a279f258655084c4003bafe08b9069721b6ae54d77a45df74c60"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/SignsTweaksRemaster.ws","ec8a1edb6482fdc0652eb15870d4d198eed56dc7186f08344286a596b37fe0cc"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/STR_Tick.ws","126b6942bd50e41b07d9c856bc487b0239d0f0f30a8c533d3369a2c54ad2d023"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/STR_Diminish.ws","1905428e1835beba59e037da661563e83b14c07341dda63e34b34d83885e7365")
    ],"Signs Tweaks Remaster");
    private static readonly RadarVariant StrAard = new(13638,"1.10.0",
    [
        new("bin/config/r4game/user_config_matrix/pc/SignsTweaksRemaster.xml","d47368c98734a279f258655084c4003bafe08b9069721b6ae54d77a45df74c60"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/SignsTweaksRemaster.ws","ec8a1edb6482fdc0652eb15870d4d198eed56dc7186f08344286a596b37fe0cc"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/STR_Tick.ws","126b6942bd50e41b07d9c856bc487b0239d0f0f30a8c533d3369a2c54ad2d023"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/STR_Aard.ws","81afb9f93fa2dca37875280a12c6883cdf01ed5fdd3b7d5d640d7cfc1ab22d65")
    ],"Signs Tweaks Remaster");
    private static readonly RadarVariant StrAutoQuen = new(13638,"1.10.0",
    [
        new("bin/config/r4game/user_config_matrix/pc/SignsTweaksRemaster.xml","d47368c98734a279f258655084c4003bafe08b9069721b6ae54d77a45df74c60"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/SignsTweaksRemaster.ws","ec8a1edb6482fdc0652eb15870d4d198eed56dc7186f08344286a596b37fe0cc"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/STR_Tick.ws","126b6942bd50e41b07d9c856bc487b0239d0f0f30a8c533d3369a2c54ad2d023"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/STR_Quen.ws","d502c2d0ec91e410794adbddf397e68b8d9d87ab63c08d5ec3ab2fdd2eb9de74"),
        new("Mods/modSignsTweaksRemaster/content/scripts/local/STR_Data.ws","6b5c792ae7cf631c89aac05ba621e738f0155679e485363ea69b1613aa80deeb")
    ],"Signs Tweaks Remaster");
    private static readonly RadarVariant CtrDamage = new(13527,"1.7.0",
    [
        new("bin/config/r4game/user_config_matrix/pc/CombatTweaksRemaster.xml","606fc3fe64cda8e25f73530cf72b3c65fc0e0d6538d75c6d44a7ad16ec1ab14a"),
        new("Mods/modCombatTweaksRemaster/content/scripts/local/CombatTweaksRemaster.ws","7f4945ba9fd9246861e94e12a7f551867b36636abdc70da34a690859b337dc2d"),
        new("Mods/modCombatTweaksRemaster/content/scripts/local/CTR_Damage.ws","738128f89338b702f535643c8dd77d89303aa994b6668ddec102acdc43cc7dff"),
        new("Mods/modCombatTweaksRemaster/content/scripts/local/CTR_Block.ws","570995d8e58bdc17632f8e0432eb1d72cf4c7cea132c8bca36c8801de87030b9"),
        new("Mods/modCombatTweaksRemaster/content/scripts/local/CTR_Stamina.ws","a79f6bd7dc41e715cf2bd176700a6eb1a9edd6371230eefcc105a29dc4b3d0cf")
    ],"Combat Tweaks Remaster");
    private static readonly RadarVariant CtrFinisher = new(13527,"1.7.0",
    [
        new("bin/config/r4game/user_config_matrix/pc/CombatTweaksRemaster.xml","606fc3fe64cda8e25f73530cf72b3c65fc0e0d6538d75c6d44a7ad16ec1ab14a"),
        new("Mods/modCombatTweaksRemaster/content/scripts/local/CombatTweaksRemaster.ws","7f4945ba9fd9246861e94e12a7f551867b36636abdc70da34a690859b337dc2d"),
        new("Mods/modCombatTweaksRemaster/content/scripts/local/CTR_Finishers.ws","a7579c5107604505701fd803c5c0c30b101fe55587a247a03faa1cb9352c931f")
    ],"Combat Tweaks Remaster");
    private static readonly RadarVariant CtrDismember = new(13527,"1.7.0",
    [
        new("bin/config/r4game/user_config_matrix/pc/CombatTweaksRemaster.xml","606fc3fe64cda8e25f73530cf72b3c65fc0e0d6538d75c6d44a7ad16ec1ab14a"),
        new("Mods/modCombatTweaksRemaster/content/scripts/local/CombatTweaksRemaster.ws","7f4945ba9fd9246861e94e12a7f551867b36636abdc70da34a690859b337dc2d"),
        new("Mods/modCombatTweaksRemaster/content/scripts/local/CTR_Dismember.ws","6ed3c4d3659a720f4ca7e2b2118bbc5bc9c99828d88e5f56b5f15b528c555449")
    ],"Combat Tweaks Remaster");

    private static readonly RadarVariant AlwaysFullExp = new(820,"5.02",
    [
        new("mods/modAlwaysFullExp/content/scripts/game/r4Game.ws","f1a181e4a351b0b29e80feb22f398d677eec0c3fd0ddc7c2df5b490e46015c6c")
    ],"Always Full Exp (Remastered)");
    private static readonly RadarVariant SetXp = new(967,"3.0",
    [
        new("bin/config/r4game/user_config_matrix/pc/SetXpMultiplierMenu.xml","1bcabcada1a89e89cbe2e51bfd202ea80f666045ca10b0a10c85102dae5d1144"),
        new("mods/modSXPM/content/scripts/local/SetXPMultiplier.ws","897c3869865ea1dd0ddee4b6c443848e538a1d1ce1411fac59f32c9272c19a5d")
    ],"Set XP Multiplier");
    private static readonly RadarVariant SetSkillPoints = new(981,"3.0",
    [
        new("bin/config/r4game/user_config_matrix/pc/SetSkillPointsPerLevelMenu.xml","febade92535214dedac3b4ce6a618ad2e8762a4156b605a9bd3bd4ebc4d1a9d0"),
        new("mods/modSSPPL/content/scripts/local/SetSkillPointsPerLevel.ws","e1cc335b40b2c59cd4ad1e517d45b96e72e2e1196e7a8e85ff9ad3cdf02c0fa6")
    ],"Set Skill Points Per Level");
    private static readonly RadarVariant PerksGeneral = new(13026,"5.02",
    [
        new("bin/config/r4game/user_config_matrix/pc/PerksAlwaysActive.xml","5fd5fb3fa914477ab4c66a2c93f74f7dad74b39090b50679b436018490841b11"),
        new("mods/modPerksAlwaysActive/content/scripts/local/PerksAlwaysActive_Effects.ws","884ebf86307b692b2a2ba8baed2861f53d70d324a69133d82f44a553a5f84853"),
        new("mods/modPerksAlwaysActive/content/scripts/local/PerksAlwaysActive_Main.ws","4e5f2cd6189924e50601b61205f0aaf236e88ea17c8a93b64f6c74f283c1834a"),
        new("mods/modPerksAlwaysActive/content/scripts/local/PerksAlwaysActive_Menu.ws","7ea8c706f5ead5ccee32d945670929e518feb036a33e7031b495c4675172af65"),
        new("mods/modPerksAlwaysActive/content/scripts/local/PerksAlwaysActive_Perk.ws","219fcd9d44e0e41a5ea267b4b44587d2213665e39cdd08fc15c60096658666c6")
    ],"Perks Always Active (General skills)");
    private static readonly RadarVariant GodQuestXP = new(7249,"V54",
    [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
        new("mods/modGodMode/content/scripts/game/r4Game.ws","e24a7f07efd419eb59443bc326d9b596e70745a1e5b39a2ed21b15da898a66e1")
    ],"God Mode – Play How You Want To");
    private static readonly RadarVariant GodKillXP = new(7249,"V54",
    [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
        new("mods/modGodMode/content/scripts/game/npc/npc.ws","8746d3e5dfeb6c85ff6dde1ce99497d4c4a3acc12d3e4e43842c68bf1f1a134c")
    ],"God Mode – Play How You Want To");
    private static readonly RadarVariant GodSkillPoints = new(7249,"V54",
    [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
        new("mods/modGodMode/content/scripts/game/gameplay/leveling/levelManager.ws","36c0cfa63e1ff25724ee5f1536077ad08d3c1a5402cbd80fb0508a78fad32d14")
    ],"God Mode – Play How You Want To");
    private static readonly RadarVariant GodSkillCost = new(7249,"V54",
    [
        new("bin/config/r4game/user_config_matrix/pc/modGodModeGUI.xml","975b349c7a98a55339c98adedbc82daaca79b3054ab6741b57e52922f59a29c1"),
        new("mods/modGodMode/content/scripts/mod/modGodModeConfig.ws","483e563e22911592fe27fc8c1265335ed6f7ae74125c43be7946853111839da9"),
        new("mods/modGodMode/content/scripts/game/gameplay/ability/PlayerAbilityManager.ws","9c55a0384b2c801694b5868f77716f6093e5147e6d659e0935a6037613c07540")
    ],"God Mode – Play How You Want To");

    private static readonly RadarRule[] VerifiedRadarRules =
    [
        new(AgTravel, FastTravelNg,
            "Schnellreise zu entdeckten Wegweisern über die Weltkarte, ohne an einem Wegweiser zu stehen (normale Erkundung).",
            "Fast travel to discovered signposts from the world map without standing at a signpost (normal exploration).",
            "普通探索时，无须站在路牌旁即可从世界地图快速前往已发现的路牌。",
            "Fast Travel Anywhere NG hat zusätzliche Sperren, etwa bei aktiven Questzielen in Innenräumen, Dialogen oder nahe deaktivierten Wegweisern. Die Mods sind nicht vollständig austauschbar. Der Hinweis bestätigt die gemeinsame Skriptfunktion, keinen Spiel-Kompatibilitätstest.",
            "Fast Travel Anywhere NG has additional restrictions, for example near active quest objectives indoors, during dialogue or near disabled signposts. The mods are not fully interchangeable. This confirms shared script functionality, not a game compatibility test.",
            "Fast Travel Anywhere NG 还有额外限制，例如室内存在活跃任务目标、对话期间或附近路牌被禁用时。两者并非完全可互换。此提示仅确认共同脚本功能，不代表游戏兼容性测试。"),
        new(AgTravel, Aqm,
            "Schnellreise zu entdeckten Wegweisern über die Weltkarte, ohne an einem Wegweiser zu stehen (normale Erkundung).",
            "Fast travel to discovered signposts from the world map without standing at a signpost (normal exploration).",
            "普通探索时，无须站在路牌旁即可从世界地图快速前往已发现的路牌。",
            "All Quest Markers on Map Remaster bietet weitere Reiseoptionen und Questmarker. Die Prüfungen unterscheiden sich; kein vollständiger Ersatz und kein Spieltest.",
            "All Quest Markers on Map Remaster offers additional travel options and quest markers. Restrictions differ; not a full replacement or game test.",
            "All Quest Markers on Map Remaster 还提供其他旅行选项和任务标记。限制条件不同；并非完全替代，也未经游戏测试。"),
        new(FastTravelNg, Aqm,
            "Schnellreise zu entdeckten Wegweisern über die Weltkarte, ohne an einem Wegweiser zu stehen (normale Erkundung).",
            "Fast travel to discovered signposts from the world map without standing at a signpost (normal exploration).",
            "普通探索时，无须站在路牌旁即可从世界地图快速前往已发现的路牌。",
            "Die Reise- und Schutzoptionen unterscheiden sich. All Quest Markers on Map Remaster enthält weitere Karten- und Questfunktionen. Kein vollständiger Ersatz und kein Spieltest.",
            "Travel and safety options differ. All Quest Markers on Map Remaster includes additional map and quest features. Not a full replacement or game test.",
            "旅行选项及保护条件不同。All Quest Markers on Map Remaster 还包含其他地图和任务功能。并非完全替代，也未经游戏测试。"),
        new(AgMapIcons, Aqm,
            "Tatsächliche Kartensymbole für noch nicht besuchte Orte statt Fragezeichen, z. B. Banditenlager.",
            "Actual map icons for unvisited locations instead of question marks, e.g. bandit camps.",
            "以实际地图图标代替未到访地点的问号，例如强盗营地。",
            "Almighty Geralt ändert dabei auch den Entdeckungsstatus; All Quest Markers on Map Remaster kann die Symbole anders darstellen, ohne Orte zwingend als entdeckt zu markieren. Kein vollständiger Ersatz und kein Spieltest.",
            "Almighty Geralt also changes discovery status; All Quest Markers on Map Remaster can change icon appearance without necessarily marking locations discovered. Not a full replacement or game test.",
            "Almighty Geralt 还会改变发现状态；All Quest Markers on Map Remaster 可改变图标显示而不一定将地点标记为已发现。并非完全替代，也未经游戏测试。"),
        new(AgMarker, Aqm,
            "Teleportieren zu einer selbst gesetzten Kartenmarkierung (normale Erkundung).",
            "Teleport to a custom map marker (normal exploration).",
            "普通探索时传送到自定义地图标记。",
            "Almighty Geralt verwendet eine Aktion für die erste oder letzte Markierung; All Quest Markers on Map Remaster erlaubt die Auswahl über die Karte. Einschränkungen unterscheiden sich. Kein vollständiger Ersatz und kein Spieltest.",
            "Almighty Geralt uses an action for the first or last marker; All Quest Markers on Map Remaster allows selection from the map. Restrictions differ. Not a full replacement or game test.",
            "Almighty Geralt 对第一个或最后一个标记执行传送操作；All Quest Markers on Map Remaster 可在地图上选择标记。限制不同。并非完全替代，也未经游戏测试。"),
        new(AgCharacter, NoFall,
            "Kein Fallschaden nach gewöhnlichen Stürzen für Geralt.",
            "No fall damage after ordinary falls for Geralt.",
            "杰洛特普通坠落时不受伤害。",
            "Almighty Geralt hat einen optionalen Schalter; PERFECT No Fall Damage verändert den Sturzschaden dauerhaft, solange das Skript installiert ist. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Almighty Geralt has an optional toggle; PERFECT No Fall Damage changes fall damage while its script is installed. Shared partial feature, not a full replacement or game test.",
            "Almighty Geralt 提供开关；PERFECT No Fall Damage 在脚本安装期间持续修改坠落伤害。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCharacter, GodFall,
            "Kein Fallschaden nach gewöhnlichen Stürzen für Geralt.",
            "No fall damage after ordinary falls for Geralt.",
            "杰洛特普通坠落时不受伤害。",
            "Beide bieten Schalter, greifen jedoch an unterschiedlichen Stellen der Landung bzw. Schadensberechnung ein. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both offer toggles but intervene at different points in landing or damage calculation. Shared partial feature, not a full replacement or game test.",
            "两者均有开关，但在着陆或伤害计算的不同环节生效。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(NoFall, GodFall,
            "Kein Fallschaden nach gewöhnlichen Stürzen für Geralt.",
            "No fall damage after ordinary falls for Geralt.",
            "杰洛特普通坠落时不受伤害。",
            "PERFECT No Fall Damage arbeitet ohne Schalter; God Mode bietet eine optionale Änderung der Landeberechnung. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "PERFECT No Fall Damage has no toggle; God Mode offers an optional landing-calculation change. Shared partial feature, not a full replacement or game test.",
            "PERFECT No Fall Damage 无开关；God Mode 提供可选着陆计算修改。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCharacter, CheatStamina,
            "Keine Ausdauerkosten für Geralt bei normalen Ausdaueraktionen (z. B. Zeichen und Sprint).",
            "No stamina cost for Geralt during ordinary stamina actions (e.g. signs and sprinting).",
            "杰洛特的普通耐力动作（如法印和冲刺）不消耗耐力。",
            "Geralt Cheats blockiert den Verbrauch ohne Menüschalter und enthält auch Schwimm- und Pferdeausdauer; Almighty Geralt besitzt separate Optionen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Geralt Cheats blocks consumption without a menu toggle and includes swimming and horse stamina; Almighty Geralt has separate options. Shared partial feature, not a full replacement or game test.",
            "Geralt Cheats 无菜单开关，并包括游泳和坐骑耐力；Almighty Geralt 提供独立选项。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCharacter, GodStamina,
            "Keine Ausdauerkosten für Geralt bei normalen Ausdaueraktionen (z. B. Zeichen und Sprint).",
            "No stamina cost for Geralt during ordinary stamina actions (e.g. signs and sprinting).",
            "杰洛特的普通耐力动作（如法印和冲刺）不消耗耐力。",
            "Almighty Geralt blockiert den Verbrauch und füllt Ausdauer nach; God Mode verändert Kosten und Verbrauch bei normalen Aktionen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Almighty Geralt blocks consumption and refills stamina; God Mode modifies costs and drain for ordinary actions. Shared partial feature, not a full replacement or game test.",
            "Almighty Geralt 阻止消耗并补充耐力；God Mode 修改普通动作的消耗。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(CheatStamina, GodStamina,
            "Keine Ausdauerkosten für Geralt bei normalen Ausdaueraktionen (z. B. Zeichen und Sprint).",
            "No stamina cost for Geralt during ordinary stamina actions (e.g. signs and sprinting).",
            "杰洛特的普通耐力动作（如法印和冲刺）不消耗耐力。",
            "Geralt Cheats wirkt ohne Menüschalter und umfasst zusätzlich Pferde- und Schwimmausdauer; God Mode bietet eine optionale Kostenänderung. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Geralt Cheats works without a menu toggle and also covers horse and swimming stamina; God Mode offers an optional cost change. Shared partial feature, not a full replacement or game test.",
            "Geralt Cheats 无菜单开关，还涵盖坐骑和游泳耐力；God Mode 提供可选消耗修改。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCharacter, CheatStamina,
            "Keine Ausdauerkosten beim normalen Galopp mit dem gerittenen Pferd.",
            "No stamina cost when galloping normally on the ridden horse.",
            "正常骑马疾驰时不消耗坐骑耐力。",
            "Geralt Cheats blockiert den Verbrauch für Pferde allgemein; Almighty Geralt beschränkt seine Option auf das gerittene Pferd. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Geralt Cheats blocks drain for horses generally; Almighty Geralt limits its option to the ridden horse. Shared partial feature, not a full replacement or game test.",
            "Geralt Cheats 阻止所有马匹耐力消耗；Almighty Geralt 的选项仅针对当前坐骑。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCharacter, HorseStamina,
            "Keine Ausdauerkosten beim normalen Galopp mit dem gerittenen Pferd.",
            "No stamina cost when galloping normally on the ridden horse.",
            "正常骑马疾驰时不消耗坐骑耐力。",
            "Infinite Horse Stamina hat eine separate Rennoption; die Hinweise gelten für normalen Galopp, nicht für jedes Pferderennen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Infinite Horse Stamina has a separate racing option; the overlap is normal galloping, not every horse race. Shared partial feature, not a full replacement or game test.",
            "Infinite Horse Stamina 有独立赛马选项；重合范围仅为普通疾驰。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(CheatStamina, HorseStamina,
            "Keine Ausdauerkosten beim normalen Galopp mit dem gerittenen Pferd.",
            "No stamina cost when galloping normally on the ridden horse.",
            "正常骑马疾驰时不消耗坐骑耐力。",
            "Geralt Cheats betrifft Pferde allgemein; Infinite Horse Stamina nur das gerittene Pferd und Rennen optional. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Geralt Cheats affects horses generally; Infinite Horse Stamina affects the ridden horse, with optional races. Shared partial feature, not a full replacement or game test.",
            "Geralt Cheats 影响所有马匹；Infinite Horse Stamina 针对当前坐骑，赛马可选。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCharacter, HealthRegen,
            "Automatische, einstellbare Regeneration von Geralts Lebensenergie auch im Kampf.",
            "Automatic, configurable regeneration of Geralt's vitality, including in combat.",
            "杰洛特的生命值可配置自动恢复，包括战斗中。",
            "Almighty Geralt regeneriert einen Prozentsatz der maximalen Lebensenergie pro Sekunde; Custom Health Regenaration erhöht die Spielattribute um feste HP-Werte außerhalb und innerhalb des Kampfes. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Almighty Geralt regenerates a percentage of maximum vitality per second; Custom Health Regenaration adds fixed HP values to game attributes in and out of combat. Shared partial feature, not a full replacement or game test.",
            "Almighty Geralt 每秒恢复最大生命值的百分比；Custom Health Regenaration 分别为战斗内外的游戏属性增加固定生命值。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCharacter, CheatHealth,
            "Schutz vor gewöhnlichem Lebensenergieverlust durch Kampfschaden für Geralt.",
            "Protection against ordinary vitality loss from combat damage for Geralt.",
            "保护杰洛特免受普通战斗伤害造成的生命值损失。",
            "Almighty Geralt nutzt Unverwundbarkeitsmodi; Geralt Cheats blockiert den Vitalitätsabzug ohne Menüschalter. Kein Nachweis für Schutz vor allen Todesursachen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Almighty Geralt uses invulnerability modes; Geralt Cheats blocks vitality drain without a menu toggle. Not proof against every cause of death. Shared partial feature, not a full replacement or game test.",
            "Almighty Geralt 使用无敌模式；Geralt Cheats 无菜单开关并阻止生命值扣除。不保证所有死亡原因均可避免。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCharacter, GodHealth,
            "Schutz vor gewöhnlichem Lebensenergieverlust durch Kampfschaden für Geralt.",
            "Protection against ordinary vitality loss from combat damage for Geralt.",
            "保护杰洛特免受普通战斗伤害造成的生命值损失。",
            "Almighty Geralt nutzt Unverwundbarkeitsmodi; God Mode greift zusätzlich in Schadensverarbeitung und Lebensenergie ein. Nicht jede Todesursache ist abgedeckt. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Almighty Geralt uses invulnerability modes; God Mode also modifies damage processing and vitality. Not every cause of death is covered. Shared partial feature, not a full replacement or game test.",
            "Almighty Geralt 使用无敌模式；God Mode 还修改伤害处理和生命值。不保证覆盖所有死亡原因。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(CheatHealth, GodHealth,
            "Schutz vor gewöhnlichem Lebensenergieverlust durch Kampfschaden für Geralt.",
            "Protection against ordinary vitality loss from combat damage for Geralt.",
            "保护杰洛特免受普通战斗伤害造成的生命值损失。",
            "Geralt Cheats blockiert direkten Vitalitätsabzug; God Mode verändert Schadensverarbeitung und Vitalität optional. Keine Garantie gegen alle Todesursachen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Geralt Cheats blocks direct vitality drain; God Mode optionally changes damage processing and vitality. No guarantee against every cause of death. Shared partial feature, not a full replacement or game test.",
            "Geralt Cheats 阻止直接生命值扣除；God Mode 可选修改伤害处理与生命值。不保证所有死亡原因。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCharacter, CheatToxicity,
            "Tränke und Absude können ohne zusätzliche Toxizität genutzt werden.",
            "Potions and decoctions can be used without additional toxicity.",
            "使用魔药和煎药时可不增加毒性。",
            "Almighty Geralt verändert die Trinkprüfung und Toxizitätswerte; Geralt Cheats verhindert die Erhöhung ohne Menüschalter. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Almighty Geralt changes drinking checks and toxicity values; Geralt Cheats blocks increases without a menu toggle. Shared partial feature, not a full replacement or game test.",
            "Almighty Geralt 修改饮用检查和毒性数值；Geralt Cheats 无菜单开关并阻止毒性增加。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCharacter, GodToxicity,
            "Tränke und Absude können ohne zusätzliche Toxizität genutzt werden.",
            "Potions and decoctions can be used without additional toxicity.",
            "使用魔药和煎药时可不增加毒性。",
            "God Mode kann den Toxizitätswert auf 0 % setzen; Almighty Geralt verhindert die Erhöhung beim Trinken. Andere Toxizitätsmechanismen unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "God Mode can set toxicity to 0%; Almighty Geralt prevents increases when drinking. Other toxicity mechanisms differ. Shared partial feature, not a full replacement or game test.",
            "God Mode 可将毒性设为 0%；Almighty Geralt 阻止饮用时毒性增加。其他毒性机制不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(CheatToxicity, GodToxicity,
            "Tränke und Absude können ohne zusätzliche Toxizität genutzt werden.",
            "Potions and decoctions can be used without additional toxicity.",
            "使用魔药和煎药时可不增加毒性。",
            "Geralt Cheats blockiert den Anstieg; God Mode kann Toxizität optional auf 0 % festsetzen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Geralt Cheats blocks increases; God Mode can optionally set toxicity to 0%. Shared partial feature, not a full replacement or game test.",
            "Geralt Cheats 阻止毒性增加；God Mode 可选择将毒性固定为 0%。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCharacter, GodAir,
            "Kein Luftverbrauch beim gewöhnlichen Tauchen.",
            "No air consumption during ordinary diving.",
            "普通潜水时不消耗空气。",
            "Almighty Geralt füllt Luft bei Bedarf nach; God Mode unterbindet den Abzug im Taucheffekt. Andere Gefahren sind nicht Teil des Hinweises. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Almighty Geralt refills air when needed; God Mode blocks drain in the diving effect. Other hazards are not covered by this notice. Shared partial feature, not a full replacement or game test.",
            "Almighty Geralt 按需补充空气；God Mode 阻止潜水效果中的消耗。此提示不涵盖其他危险。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgLoot, SeamlessLoot,
            "Automatisches Plündern gewöhnlicher Leichen in der Nähe bei normaler Erkundung.",
            "Automatically loot nearby ordinary corpses during normal exploration.",
            "普通探索时自动搜刮附近普通尸体。",
            "Seamless AutoLoot und Almighty Geralt bieten unterschiedliche Filter, Reichweiten und Quest-/Diebstahlschutzregeln. Der Hinweis gilt nur für gewöhnliche, zugängliche Beute. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Seamless AutoLoot and Almighty Geralt have different filters, ranges and quest/theft safeguards. The overlap applies only to ordinary accessible loot. Shared partial feature, not a full replacement or game test.",
            "Seamless AutoLoot 与 Almighty Geralt 的筛选、距离及任务和盗窃保护不同，仅提示普通可获取战利品。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgLoot, SeamlessLoot,
            "Automatische Beuteaufnahme aus gewöhnlichen unverschlossenen Behältern in der Nähe.",
            "Automatically collect loot from nearby ordinary unlocked containers.",
            "自动搜刮附近普通未上锁容器。",
            "Seamless AutoLoot und Almighty Geralt bieten unterschiedliche Filter, Reichweiten und Quest-/Diebstahlschutzregeln. Der Hinweis gilt nur für gewöhnliche, zugängliche Beute. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Seamless AutoLoot and Almighty Geralt have different filters, ranges and quest/theft safeguards. The overlap applies only to ordinary accessible loot. Shared partial feature, not a full replacement or game test.",
            "Seamless AutoLoot 与 Almighty Geralt 的筛选、距离及任务和盗窃保护不同，仅提示普通可获取战利品。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgLoot, SeamlessLoot,
            "Automatisches Sammeln von Kräutern in einem einstellbaren Umkreis außerhalb des Kampfes.",
            "Automatic collection of herbs within a configurable radius outside combat.",
            "非战斗时在可配置半径内自动采集草药。",
            "Seamless AutoLoot und Almighty Geralt bieten unterschiedliche Filter, Reichweiten und Quest-/Diebstahlschutzregeln. Der Hinweis gilt nur für gewöhnliche, zugängliche Beute. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Seamless AutoLoot and Almighty Geralt have different filters, ranges and quest/theft safeguards. The overlap applies only to ordinary accessible loot. Shared partial feature, not a full replacement or game test.",
            "Seamless AutoLoot 与 Almighty Geralt 的筛选、距离及任务和盗窃保护不同，仅提示普通可获取战利品。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgLoot, HerbLoot,
            "Automatisches Sammeln von Kräutern in einem einstellbaren Umkreis außerhalb des Kampfes.",
            "Automatic collection of herbs within a configurable radius outside combat.",
            "非战斗时在可配置半径内自动采集草药。",
            "Auto Loot Herbs ist auf Pflanzen spezialisiert; Almighty Geralt bietet weitere Beutequellen und Filter. Kampfsperren und Reichweiten unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Auto Loot Herbs specializes in plants; Almighty Geralt has more loot sources and filters. Combat restrictions and ranges differ. Shared partial feature, not a full replacement or game test.",
            "Auto Loot Herbs 专注于植物；Almighty Geralt 还支持其他来源与筛选。战斗限制和范围不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(SeamlessLoot, HerbLoot,
            "Automatisches Sammeln von Kräutern in einem einstellbaren Umkreis außerhalb des Kampfes.",
            "Automatic collection of herbs within a configurable radius outside combat.",
            "非战斗时在可配置半径内自动采集草药。",
            "Auto Loot Herbs ist auf Pflanzen spezialisiert; Seamless AutoLoot prüft weitere Beute- und Sicherheitsregeln. Reichweiten unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Auto Loot Herbs specializes in plants; Seamless AutoLoot applies additional loot and safety rules. Ranges differ. Shared partial feature, not a full replacement or game test.",
            "Auto Loot Herbs 专注于植物；Seamless AutoLoot 有更多战利品与安全规则。范围不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgLoot, SeamlessLoot,
            "Bei manuellem Öffnen gewöhnlicher Behälter Beute ohne separates Beutefenster übernehmen.",
            "Collect loot without a separate loot window when manually opening ordinary containers.",
            "手动打开普通容器时直接收取战利品，无需独立战利品窗口。",
            "Almighty Geralt nimmt beim Öffnen alles; Seamless AutoLoot kann Filter und Schutzregeln anwenden und zeigt bei Restinhalt das Fenster. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Almighty Geralt takes all on opening; Seamless AutoLoot can apply filters and safeguards and shows the window if items remain. Shared partial feature, not a full replacement or game test.",
            "Almighty Geralt 打开时全部收取；Seamless AutoLoot 可应用筛选和保护，剩余物品仍显示窗口。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgLoot, SeamlessLoot,
            "Beute aus gewöhnlichen Behältern in der Umgebung per einmaliger Aktion einsammeln.",
            "Collect loot from ordinary nearby containers with a single action.",
            "通过一次操作收取附近普通容器中的战利品。",
            "Almighty Geralt bietet eine Menüaktion auch ohne Autoloot; Seamless AutoLoot eine manuelle Sammelfunktion mit eigenen Schutzregeln und optionaler Tastenbelegung. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Almighty Geralt offers a menu action even with auto-loot off; Seamless AutoLoot offers manual collection with its own safeguards and optional key bindings. Shared partial feature, not a full replacement or game test.",
            "Almighty Geralt 提供独立菜单操作；Seamless AutoLoot 提供带保护规则和可选快捷键的手动收集。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgItems, StashAccess,
            "Die eigene Lagertruhe von unterwegs öffnen, ohne zur Truhe zurückzukehren (normale Erkundung).",
            "Open the personal stash remotely without returning to the chest (normal exploration).",
            "普通探索时无需返回储物箱即可远程打开个人储物箱。",
            "Almighty Geralt öffnet die Truhe per Aktion; Quick Access Stash ergänzt einen Glossar-Reiter und sperrt den Zugriff bei Kampf oder Ciri. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Almighty Geralt opens the stash via an action; Quick Access Stash adds a glossary tab and blocks combat or Ciri access. Shared partial feature, not a full replacement or game test.",
            "Almighty Geralt 通过操作打开储物箱；Quick Access Stash 添加词条页签，并限制战斗或希里时访问。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCharacter, NoWeight,
            "Laufen und Sprinten mit einer über dem normalen Traggewichtslimit liegenden Last.",
            "Run and sprint while carrying a load above the normal weight limit.",
            "携带超过普通负重上限的物品时仍可奔跑和冲刺。",
            "Almighty Geralt entfernt den Überlastungszustand; No Inventory Weight Limit setzt zusätzlich die gemeldete Last auf null und erhöht das Limit. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Almighty Geralt removes the overburdened state; No Inventory Weight Limit additionally sets reported load to zero and increases the limit. Shared partial feature, not a full replacement or game test.",
            "Almighty Geralt 移除超重状态；No Inventory Weight Limit 还将显示负重置零并提高上限。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCharacter, QolWeight,
            "Laufen und Sprinten mit einer über dem normalen Traggewichtslimit liegenden Last.",
            "Run and sprint while carrying a load above the normal weight limit.",
            "携带超过普通负重上限的物品时仍可奔跑和冲刺。",
            "Witcher's Quality of Life erhöht das Limit auf 99.999; dies ist keine unbegrenzte Tragfähigkeit. Überschneidung nur bei Lasten unter diesem erhöhten Limit. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Witcher's Quality of Life raises the limit to 99,999; this is not unlimited capacity. Overlap only for loads below this raised limit. Shared partial feature, not a full replacement or game test.",
            "Witcher's Quality of Life 将上限提高至 99,999，并非无限负重。仅在提高后的上限内重合。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(NoWeight, QolWeight,
            "Laufen und Sprinten mit einer über dem normalen Traggewichtslimit liegenden Last.",
            "Run and sprint while carrying a load above the normal weight limit.",
            "携带超过普通负重上限的物品时仍可奔跑和冲刺。",
            "Witcher's Quality of Life erhöht das Limit auf 99.999; dies ist keine unbegrenzte Tragfähigkeit. Überschneidung nur bei Lasten unter diesem erhöhten Limit. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Witcher's Quality of Life raises the limit to 99,999; this is not unlimited capacity. Overlap only for loads below this raised limit. Shared partial feature, not a full replacement or game test.",
            "Witcher's Quality of Life 将上限提高至 99,999，并非无限负重。仅在提高后的上限内重合。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgItems, QolEquip,
            "Geralts Ausrüstung ohne die normale Gegenstandsstufen-Anforderung anlegen.",
            "Equip Geralt's gear without the normal item-level requirement.",
            "杰洛特可无视通常的物品等级要求装备物品。",
            "Die Stufenprüfung wird in den Skripten umgangen; Anzeige und Sonderprüfungen können sich unterscheiden. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "The scripts bypass the level requirement; display behavior and special checks may differ. Shared partial feature, not a full replacement or game test.",
            "脚本绕过等级要求；界面显示及特殊检查可能不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgItems, GodEquip,
            "Geralts Ausrüstung ohne die normale Gegenstandsstufen-Anforderung anlegen.",
            "Equip Geralt's gear without the normal item-level requirement.",
            "杰洛特可无视通常的物品等级要求装备物品。",
            "Die Stufenprüfung wird in den Skripten umgangen; Anzeige und Sonderprüfungen können sich unterscheiden. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "The scripts bypass the level requirement; display behavior and special checks may differ. Shared partial feature, not a full replacement or game test.",
            "脚本绕过等级要求；界面显示及特殊检查可能不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(GodEquip, QolEquip,
            "Geralts Ausrüstung ohne die normale Gegenstandsstufen-Anforderung anlegen.",
            "Equip Geralt's gear without the normal item-level requirement.",
            "杰洛特可无视通常的物品等级要求装备物品。",
            "Die Stufenprüfung wird in den Skripten umgangen; Anzeige und Sonderprüfungen können sich unterscheiden. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "The scripts bypass the level requirement; display behavior and special checks may differ. Shared partial feature, not a full replacement or game test.",
            "脚本绕过等级要求；界面显示及特殊检查可能不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCharacter, QolFall,
            "Kein Fallschaden nach gewöhnlichen Stürzen für Geralt.",
            "No fall damage after ordinary falls for Geralt.",
            "杰洛特普通坠落时不受伤害。",
            "Witcher's Quality of Life umgeht den Sturzschaden im Spieler-Skript; die verglichenen Mods haben unterschiedliche Schalter und Eingriffspunkte. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Witcher's Quality of Life bypasses fall damage in the player script; the compared mods have different toggles and intervention points. Shared partial feature, not a full replacement or game test.",
            "Witcher's Quality of Life 在玩家脚本中绕过坠落伤害；对比模组的开关与实现位置不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(NoFall, QolFall,
            "Kein Fallschaden nach gewöhnlichen Stürzen für Geralt.",
            "No fall damage after ordinary falls for Geralt.",
            "杰洛特普通坠落时不受伤害。",
            "Witcher's Quality of Life umgeht den Sturzschaden im Spieler-Skript; die verglichenen Mods haben unterschiedliche Schalter und Eingriffspunkte. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Witcher's Quality of Life bypasses fall damage in the player script; the compared mods have different toggles and intervention points. Shared partial feature, not a full replacement or game test.",
            "Witcher's Quality of Life 在玩家脚本中绕过坠落伤害；对比模组的开关与实现位置不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(GodFall, QolFall,
            "Kein Fallschaden nach gewöhnlichen Stürzen für Geralt.",
            "No fall damage after ordinary falls for Geralt.",
            "杰洛特普通坠落时不受伤害。",
            "Witcher's Quality of Life umgeht den Sturzschaden im Spieler-Skript; die verglichenen Mods haben unterschiedliche Schalter und Eingriffspunkte. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Witcher's Quality of Life bypasses fall damage in the player script; the compared mods have different toggles and intervention points. Shared partial feature, not a full replacement or game test.",
            "Witcher's Quality of Life 在玩家脚本中绕过坠落伤害；对比模组的开关与实现位置不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgTravel, QolTravel,
            "Schnellreise zu entdeckten Wegweisern über die Weltkarte, ohne an einem Wegweiser zu stehen (normale Erkundung).",
            "Fast travel to discovered signposts from the world map without standing at a signpost (normal exploration).",
            "普通探索时，无须站在路牌旁即可从世界地图快速前往已发现的路牌。",
            "Witcher's Quality of Life setzt die Schnellreise-Erlaubnis; andere Reise- und Schutzoptionen können sich unterscheiden. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Witcher's Quality of Life grants fast-travel permission; other travel options and restrictions may differ. Shared partial feature, not a full replacement or game test.",
            "Witcher's Quality of Life 设置快速旅行许可；其他旅行选项及限制可能不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(FastTravelNg, QolTravel,
            "Schnellreise zu entdeckten Wegweisern über die Weltkarte, ohne an einem Wegweiser zu stehen (normale Erkundung).",
            "Fast travel to discovered signposts from the world map without standing at a signpost (normal exploration).",
            "普通探索时，无须站在路牌旁即可从世界地图快速前往已发现的路牌。",
            "Witcher's Quality of Life setzt die Schnellreise-Erlaubnis; andere Reise- und Schutzoptionen können sich unterscheiden. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Witcher's Quality of Life grants fast-travel permission; other travel options and restrictions may differ. Shared partial feature, not a full replacement or game test.",
            "Witcher's Quality of Life 设置快速旅行许可；其他旅行选项及限制可能不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(Aqm, QolTravel,
            "Schnellreise zu entdeckten Wegweisern über die Weltkarte, ohne an einem Wegweiser zu stehen (normale Erkundung).",
            "Fast travel to discovered signposts from the world map without standing at a signpost (normal exploration).",
            "普通探索时，无须站在路牌旁即可从世界地图快速前往已发现的路牌。",
            "Witcher's Quality of Life setzt die Schnellreise-Erlaubnis; andere Reise- und Schutzoptionen können sich unterscheiden. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Witcher's Quality of Life grants fast-travel permission; other travel options and restrictions may differ. Shared partial feature, not a full replacement or game test.",
            "Witcher's Quality of Life 设置快速旅行许可；其他旅行选项及限制可能不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgTravel, GodTravel,
            "Schnellreise zu entdeckten Wegweisern über die Weltkarte, ohne an einem Wegweiser zu stehen (normale Erkundung).",
            "Fast travel to discovered signposts from the world map without standing at a signpost (normal exploration).",
            "普通探索时，无须站在路牌旁即可从世界地图快速前往已发现的路牌。",
            "God Mode umgeht die Wegweiser-Anforderung im Kartenmenü, behält aber weitere Spielprüfungen bei. Andere Reise- und Schutzoptionen unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "God Mode bypasses the signpost requirement in the map menu but retains other game checks. Travel options and restrictions differ. Shared partial feature, not a full replacement or game test.",
            "God Mode 在地图菜单中绕过路牌要求，但保留其他游戏检查。旅行选项及限制不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(FastTravelNg, GodTravel,
            "Schnellreise zu entdeckten Wegweisern über die Weltkarte, ohne an einem Wegweiser zu stehen (normale Erkundung).",
            "Fast travel to discovered signposts from the world map without standing at a signpost (normal exploration).",
            "普通探索时，无须站在路牌旁即可从世界地图快速前往已发现的路牌。",
            "God Mode umgeht die Wegweiser-Anforderung im Kartenmenü, behält aber weitere Spielprüfungen bei. Andere Reise- und Schutzoptionen unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "God Mode bypasses the signpost requirement in the map menu but retains other game checks. Travel options and restrictions differ. Shared partial feature, not a full replacement or game test.",
            "God Mode 在地图菜单中绕过路牌要求，但保留其他游戏检查。旅行选项及限制不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(Aqm, GodTravel,
            "Schnellreise zu entdeckten Wegweisern über die Weltkarte, ohne an einem Wegweiser zu stehen (normale Erkundung).",
            "Fast travel to discovered signposts from the world map without standing at a signpost (normal exploration).",
            "普通探索时，无须站在路牌旁即可从世界地图快速前往已发现的路牌。",
            "God Mode umgeht die Wegweiser-Anforderung im Kartenmenü, behält aber weitere Spielprüfungen bei. Andere Reise- und Schutzoptionen unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "God Mode bypasses the signpost requirement in the map menu but retains other game checks. Travel options and restrictions differ. Shared partial feature, not a full replacement or game test.",
            "God Mode 在地图菜单中绕过路牌要求，但保留其他游戏检查。旅行选项及限制不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(QolTravel, GodTravel,
            "Schnellreise zu entdeckten Wegweisern über die Weltkarte, ohne an einem Wegweiser zu stehen (normale Erkundung).",
            "Fast travel to discovered signposts from the world map without standing at a signpost (normal exploration).",
            "普通探索时，无须站在路牌旁即可从世界地图快速前往已发现的路牌。",
            "God Mode umgeht die Wegweiser-Anforderung im Kartenmenü, behält aber weitere Spielprüfungen bei. Andere Reise- und Schutzoptionen unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "God Mode bypasses the signpost requirement in the map menu but retains other game checks. Travel options and restrictions differ. Shared partial feature, not a full replacement or game test.",
            "God Mode 在地图菜单中绕过路牌要求，但保留其他游戏检查。旅行选项及限制不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCharacter, QolToxicityDamage,
            "Kein Lebensenergieverlust durch den Schaden hoher Toxizität.",
            "No vitality loss from high-toxicity damage.",
            "高毒性伤害不扣除生命值。",
            "Beide unterbinden den Schadenspfad des Toxizitätseffekts, nicht zwingend den Anstieg der Toxizität selbst. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both suppress the damage path of the toxicity effect, not necessarily the increase in toxicity itself. Shared partial feature, not a full replacement or game test.",
            "两者阻止毒性效果的伤害路径，但不一定阻止毒性本身增加。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgLoot, AutoTakeAll,
            "Automatisches Plündern gewöhnlicher Leichen in der Nähe bei normaler Erkundung.",
            "Automatically loot nearby ordinary corpses during normal exploration.",
            "普通探索时自动搜刮附近普通尸体。",
            "Auto Take All bietet einen eigenen Modus für Leichen; Filter, Quest- und Diebstahlschutz unterscheiden sich. Auto Take All setzt zusätzlich Shared Utils voraus; dessen Installation wird hier nicht geprüft. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Auto Take All has a separate corpse mode; filters, quest and theft safeguards differ. Auto Take All also requires Shared Utils; its installation is not checked here. Shared partial feature, not a full replacement or game test.",
            "Auto Take All 有独立尸体模式；筛选、任务及盗窃保护不同。 Auto Take All 还需要 Shared Utils；此处不检查其安装情况。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(SeamlessLoot, AutoTakeAll,
            "Automatisches Plündern gewöhnlicher Leichen in der Nähe bei normaler Erkundung.",
            "Automatically loot nearby ordinary corpses during normal exploration.",
            "普通探索时自动搜刮附近普通尸体。",
            "Auto Take All bietet einen eigenen Modus für Leichen; Filter, Quest- und Diebstahlschutz unterscheiden sich. Auto Take All setzt zusätzlich Shared Utils voraus; dessen Installation wird hier nicht geprüft. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Auto Take All has a separate corpse mode; filters, quest and theft safeguards differ. Auto Take All also requires Shared Utils; its installation is not checked here. Shared partial feature, not a full replacement or game test.",
            "Auto Take All 有独立尸体模式；筛选、任务及盗窃保护不同。 Auto Take All 还需要 Shared Utils；此处不检查其安装情况。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgLoot, AutoTakeAll,
            "Automatische Beuteaufnahme aus gewöhnlichen unverschlossenen Behältern in der Nähe.",
            "Automatically collect loot from nearby ordinary unlocked containers.",
            "自动搜刮附近普通未上锁容器。",
            "Auto Take All bietet einen eigenen Behältermodus und prüft unter anderem Sichtlinie und Filter. Schutzregeln unterscheiden sich. Auto Take All setzt zusätzlich Shared Utils voraus; dessen Installation wird hier nicht geprüft. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Auto Take All offers a separate container mode with checks including line of sight and filters. Safeguards differ. Auto Take All also requires Shared Utils; its installation is not checked here. Shared partial feature, not a full replacement or game test.",
            "Auto Take All 有独立容器模式，并检查视线及筛选等条件。保护规则不同。 Auto Take All 还需要 Shared Utils；此处不检查其安装情况。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(SeamlessLoot, AutoTakeAll,
            "Automatische Beuteaufnahme aus gewöhnlichen unverschlossenen Behältern in der Nähe.",
            "Automatically collect loot from nearby ordinary unlocked containers.",
            "自动搜刮附近普通未上锁容器。",
            "Auto Take All bietet einen eigenen Behältermodus und prüft unter anderem Sichtlinie und Filter. Schutzregeln unterscheiden sich. Auto Take All setzt zusätzlich Shared Utils voraus; dessen Installation wird hier nicht geprüft. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Auto Take All offers a separate container mode with checks including line of sight and filters. Safeguards differ. Auto Take All also requires Shared Utils; its installation is not checked here. Shared partial feature, not a full replacement or game test.",
            "Auto Take All 有独立容器模式，并检查视线及筛选等条件。保护规则不同。 Auto Take All 还需要 Shared Utils；此处不检查其安装情况。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgLoot, AutoTakeAll,
            "Automatisches Sammeln von Kräutern in einem einstellbaren Umkreis außerhalb des Kampfes.",
            "Automatic collection of herbs within a configurable radius outside combat.",
            "非战斗时在可配置半径内自动采集草药。",
            "Auto Take All bietet einen eigenen Kräutermodus. Reichweiten, Filter und Schutzregeln können abweichen. Auto Take All setzt zusätzlich Shared Utils voraus; dessen Installation wird hier nicht geprüft. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Auto Take All offers a separate herb mode. Ranges, filters and safeguards may differ. Auto Take All also requires Shared Utils; its installation is not checked here. Shared partial feature, not a full replacement or game test.",
            "Auto Take All 有独立草药模式。范围、筛选与保护规则可能不同。 Auto Take All 还需要 Shared Utils；此处不检查其安装情况。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(SeamlessLoot, AutoTakeAll,
            "Automatisches Sammeln von Kräutern in einem einstellbaren Umkreis außerhalb des Kampfes.",
            "Automatic collection of herbs within a configurable radius outside combat.",
            "非战斗时在可配置半径内自动采集草药。",
            "Auto Take All bietet einen eigenen Kräutermodus. Reichweiten, Filter und Schutzregeln können abweichen. Auto Take All setzt zusätzlich Shared Utils voraus; dessen Installation wird hier nicht geprüft. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Auto Take All offers a separate herb mode. Ranges, filters and safeguards may differ. Auto Take All also requires Shared Utils; its installation is not checked here. Shared partial feature, not a full replacement or game test.",
            "Auto Take All 有独立草药模式。范围、筛选与保护规则可能不同。 Auto Take All 还需要 Shared Utils；此处不检查其安装情况。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(HerbLoot, AutoTakeAll,
            "Automatisches Sammeln von Kräutern in einem einstellbaren Umkreis außerhalb des Kampfes.",
            "Automatic collection of herbs within a configurable radius outside combat.",
            "非战斗时在可配置半径内自动采集草药。",
            "Auto Take All bietet einen eigenen Kräutermodus. Reichweiten, Filter und Schutzregeln können abweichen. Auto Take All setzt zusätzlich Shared Utils voraus; dessen Installation wird hier nicht geprüft. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Auto Take All offers a separate herb mode. Ranges, filters and safeguards may differ. Auto Take All also requires Shared Utils; its installation is not checked here. Shared partial feature, not a full replacement or game test.",
            "Auto Take All 有独立草药模式。范围、筛选与保护规则可能不同。 Auto Take All 还需要 Shared Utils；此处不检查其安装情况。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgLoot, AutoTakeAll,
            "Bei manuellem Öffnen gewöhnlicher Behälter Beute ohne separates Beutefenster übernehmen.",
            "Collect loot without a separate loot window when manually opening ordinary containers.",
            "手动打开普通容器时直接收取战利品，无需独立战利品窗口。",
            "Auto Take All bietet je Beutequelle einen Direktaufnahme-Modus und kann bei gefilterten Gegenständen auf das Beutefenster zurückfallen. Auto Take All setzt zusätzlich Shared Utils voraus; dessen Installation wird hier nicht geprüft. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Auto Take All offers a direct-collection mode per source and can fall back to the loot window for filtered items. Auto Take All also requires Shared Utils; its installation is not checked here. Shared partial feature, not a full replacement or game test.",
            "Auto Take All 每种来源都有直接收集模式，筛选物品时可回退到战利品窗口。 Auto Take All 还需要 Shared Utils；此处不检查其安装情况。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(SeamlessLoot, AutoTakeAll,
            "Bei manuellem Öffnen gewöhnlicher Behälter Beute ohne separates Beutefenster übernehmen.",
            "Collect loot without a separate loot window when manually opening ordinary containers.",
            "手动打开普通容器时直接收取战利品，无需独立战利品窗口。",
            "Auto Take All bietet je Beutequelle einen Direktaufnahme-Modus und kann bei gefilterten Gegenständen auf das Beutefenster zurückfallen. Auto Take All setzt zusätzlich Shared Utils voraus; dessen Installation wird hier nicht geprüft. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Auto Take All offers a direct-collection mode per source and can fall back to the loot window for filtered items. Auto Take All also requires Shared Utils; its installation is not checked here. Shared partial feature, not a full replacement or game test.",
            "Auto Take All 每种来源都有直接收集模式，筛选物品时可回退到战利品窗口。 Auto Take All 还需要 Shared Utils；此处不检查其安装情况。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgLoot, AutoTakeAll,
            "Beute aus gewöhnlichen Behältern in der Umgebung per einmaliger Aktion einsammeln.",
            "Collect loot from ordinary nearby containers with a single action.",
            "通过一次操作收取附近普通容器中的战利品。",
            "Auto Take All hat eine optionale Hotkey-Sammelfunktion für Quellen im Modus Convenient; Bedienung und Regeln können abweichen. Auto Take All setzt zusätzlich Shared Utils voraus; dessen Installation wird hier nicht geprüft. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Auto Take All has an optional hotkey sweep for sources in Convenient mode; operation and rules may differ. Auto Take All also requires Shared Utils; its installation is not checked here. Shared partial feature, not a full replacement or game test.",
            "Auto Take All 为 Convenient 模式来源提供可选快捷键收集；操作和规则可能不同。 Auto Take All 还需要 Shared Utils；此处不检查其安装情况。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(SeamlessLoot, AutoTakeAll,
            "Beute aus gewöhnlichen Behältern in der Umgebung per einmaliger Aktion einsammeln.",
            "Collect loot from ordinary nearby containers with a single action.",
            "通过一次操作收取附近普通容器中的战利品。",
            "Auto Take All hat eine optionale Hotkey-Sammelfunktion für Quellen im Modus Convenient; Bedienung und Regeln können abweichen. Auto Take All setzt zusätzlich Shared Utils voraus; dessen Installation wird hier nicht geprüft. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Auto Take All has an optional hotkey sweep for sources in Convenient mode; operation and rules may differ. Auto Take All also requires Shared Utils; its installation is not checked here. Shared partial feature, not a full replacement or game test.",
            "Auto Take All 为 Convenient 模式来源提供可选快捷键收集；操作和规则可能不同。 Auto Take All 还需要 Shared Utils；此处不检查其安装情况。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgItems, CheatItems,
            "Tränke verlieren bei normaler Benutzung keine Ladungen.",
            "Potions do not lose charges during normal use.",
            "正常饮用药水时不消耗次数。",
            "AG füllt auch bereits verbrauchte Ladungen auf; Geralt Cheats unterbindet den Ladungsabzug allgemein. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG also refills depleted charges; Geralt Cheats prevents charge removal generally. Shared partial feature, not a full replacement or game test.",
            "AG 还会补充已消耗次数；Geralt Cheats 普遍阻止次数扣除。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgItems, GodPotion,
            "Tränke verlieren bei normaler Benutzung keine Ladungen.",
            "Potions do not lose charges during normal use.",
            "正常饮用药水时不消耗次数。",
            "AG füllt auch bereits verbrauchte Ladungen auf; God Mode überspringt den Abzug beim Trinken. Toxizitätsprüfungen sind davon getrennt. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG also refills depleted charges; God Mode skips the deduction when drinking. Toxicity checks are separate. Shared partial feature, not a full replacement or game test.",
            "AG 还会补充已消耗次数；God Mode 跳过饮用时扣除。毒性检查另算。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(CheatItems, GodPotion,
            "Tränke verlieren bei normaler Benutzung keine Ladungen.",
            "Potions do not lose charges during normal use.",
            "正常饮用药水时不消耗次数。",
            "Geralt Cheats blockiert den allgemeinen Ladungsabzug; God Mode überspringt ihn beim Trinken. Toxizitätsprüfungen bleiben getrennt. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Geralt Cheats blocks general charge removal; God Mode skips it when drinking. Toxicity checks are separate. Shared partial feature, not a full replacement or game test.",
            "Geralt Cheats 阻止通用次数扣除；God Mode 跳过饮用时扣除。毒性检查另算。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgItems, CheatItems,
            "Absude verlieren bei normaler Benutzung keine Ladungen.",
            "Decoctions do not lose charges during normal use.",
            "正常饮用煎药时不消耗次数。",
            "AG erfasst Absude ausdrücklich als Mutagen-Tränke und füllt Ladungen nach; Geralt Cheats blockiert den allgemeinen Ladungsabzug. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG explicitly handles decoctions as mutagen potions and refills charges; Geralt Cheats blocks general charge removal. Shared partial feature, not a full replacement or game test.",
            "AG 明确处理突变煎药并补充次数；Geralt Cheats 阻止通用次数扣除。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgItems, GodPotion,
            "Absude verlieren bei normaler Benutzung keine Ladungen.",
            "Decoctions do not lose charges during normal use.",
            "正常饮用煎药时不消耗次数。",
            "God Mode nutzt denselben Trinkpfad für Mutagen-Tränke; AG füllt zusätzlich Ladungen auf. Die Toxizität ist eine eigene Funktion. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "God Mode uses the same drinking path for mutagen potions; AG also refills charges. Toxicity is a separate feature. Shared partial feature, not a full replacement or game test.",
            "God Mode 对突变煎药使用同一饮用流程；AG 还会补充次数。毒性是独立功能。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(CheatItems, GodPotion,
            "Absude verlieren bei normaler Benutzung keine Ladungen.",
            "Decoctions do not lose charges during normal use.",
            "正常饮用煎药时不消耗次数。",
            "God Mode überspringt den Abzug im gemeinsamen Trinkpfad; Geralt Cheats blockiert ihn allgemein. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "God Mode skips the deduction in the shared drinking path; Geralt Cheats blocks it generally. Shared partial feature, not a full replacement or game test.",
            "God Mode 跳过共用饮用流程的扣除；Geralt Cheats 普遍阻止扣除。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgItems, CheatItems,
            "Normale Hexerbomben verlieren beim Werfen keine Ladungen.",
            "Ordinary witcher bombs do not lose charges when thrown.",
            "普通猎魔人炸弹投掷时不消耗次数。",
            "AG füllt auch verbrauchte Ladungen wieder auf; Geralt Cheats blockiert den allgemeinen Ladungsabzug. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG also refills spent charges; Geralt Cheats blocks general charge removal. Shared partial feature, not a full replacement or game test.",
            "AG 还会补充已消耗次数；Geralt Cheats 阻止通用次数扣除。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgItems, GodBomb,
            "Normale Hexerbomben verlieren beim Werfen keine Ladungen.",
            "Ordinary witcher bombs do not lose charges when thrown.",
            "普通猎魔人炸弹投掷时不消耗次数。",
            "God Mode überspringt einen größeren Teil des Wurfpfads; AG füllt zusätzlich Ladungen auf. Abklingzeit und Nestverhalten können abweichen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "God Mode skips a larger part of the throwing path; AG also refills charges. Cooldown and nest behavior may differ. Shared partial feature, not a full replacement or game test.",
            "God Mode 跳过投掷流程的较大部分；AG 还会补充次数。冷却与巢穴行为可能不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(CheatItems, GodBomb,
            "Normale Hexerbomben verlieren beim Werfen keine Ladungen.",
            "Ordinary witcher bombs do not lose charges when thrown.",
            "普通猎魔人炸弹投掷时不消耗次数。",
            "Geralt Cheats blockiert den Ladungsabzug; God Mode überspringt einen größeren Teil des Wurfpfads. Abklingzeit und Nestverhalten können abweichen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Geralt Cheats blocks charge removal; God Mode skips a larger part of the throwing path. Cooldown and nest behavior may differ. Shared partial feature, not a full replacement or game test.",
            "Geralt Cheats 阻止次数扣除；God Mode 跳过投掷流程的较大部分。冷却与巢穴行为可能不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgItems, GodOil,
            "Aufgetragene Schwertöle verlieren bei normalen Treffern keine Ladungen.",
            "Applied blade oils do not lose charges on ordinary hits.",
            "涂在剑上的剑油在普通命中时不消耗次数。",
            "AG blockiert den Ladungsabzug am Öleffekt; God Mode überspringt die Abnahme beim Schwerttreffer. Automatisches Auftragen ist nicht Teil dieser Regel. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG blocks charge removal on the oil effect; God Mode skips the deduction on sword hits. Automatic application is not covered. Shared partial feature, not a full replacement or game test.",
            "AG 阻止剑油效果次数扣除；God Mode 跳过剑命中时的扣除。不涉及自动涂油。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(CheatItems, GodBolt,
            "Verbrauch normaler Armbrustbolzen beim regulären Schuss verhindern.",
            "Prevent consumption of ordinary crossbow bolts during regular shots.",
            "普通射击时阻止弩箭消耗。",
            "Geralt Cheats setzt kurzzeitig den vorhandenen Debug-Fakt; God Mode überspringt die Entnahme direkt. AG füllt dagegen den Vorrat nach und ist hier nicht enthalten. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Geralt Cheats briefly sets the existing debug fact; God Mode skips removal directly. AG instead refills the stack and is not included here. Shared partial feature, not a full replacement or game test.",
            "Geralt Cheats 短暂设置已有调试标记；God Mode 直接跳过扣除。AG 则补充库存，因此不在此规则中。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgReload, GodReload,
            "Die Nachladeanimation der Armbrust bei normalen Schüssen überspringen.",
            "Skip the crossbow reload animation during regular shots.",
            "普通射击时跳过弩的装填动画。",
            "Beide überspringen die Nachladeanimation im gleichen Skriptpfad. Unbegrenzte Munition ist eine eigene Funktion. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both skip the reload animation in the same script path. Unlimited ammunition is a separate feature. Shared partial feature, not a full replacement or game test.",
            "两者在同一脚本流程跳过装填动画。无限弹药是独立功能。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCraft, GodCraft,
            "Materialanforderungen gewöhnlicher Schmiede-Baupläne auf null setzen.",
            "Set material requirements of ordinary crafting diagrams to zero.",
            "将普通锻造图纸所需材料数量设为零。",
            "Beide setzen die Rezeptmengen auf null. Andere Voraussetzungen und Sonderfälle bei der Herstellung bleiben möglich; Gebühren sind davon getrennt. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both zero the recipe quantities. Other requirements and special crafting cases may remain; fees are separate. Shared partial feature, not a full replacement or game test.",
            "两者将图纸材料数量归零。仍可能有其他要求及特殊制作情形；费用另算。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCraft, GodAlchemy,
            "Zutatenanforderungen gewöhnlicher Alchemierezepte auf null setzen.",
            "Set ingredient requirements of ordinary alchemy recipes to zero.",
            "将普通炼金配方所需材料数量设为零。",
            "Beide setzen Rezeptmengen auf null; bei Aufwertung bestehender Alchemiegegenstände sind abweichende Verbrauchspfade möglich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both zero recipe quantities; upgrading existing alchemy items can involve different consumption paths. Shared partial feature, not a full replacement or game test.",
            "两者将配方数量归零；升级已有炼金物品可能经过不同消耗流程。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCraft, GodMerchantMoney,
            "Kronenvorrat gewöhnlicher Händler beim Gespräch auf einen einstellbaren Mindestbetrag auffüllen.",
            "Top up ordinary merchants' crowns to a configurable minimum when starting a conversation.",
            "与普通商人交谈时将其金币补充至可配置的最低金额。",
            "AG prüft Spielerinteraktion und endliche Händlerkasse; God Mode nimmt Alchemisten mit einem bestimmten Inventar-Tag aus und rechnet in Tausenderbeträgen. Sortiment und Wiederauffüllzeiten sind nicht Teil der Regel. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG checks player interaction and finite merchant funds; God Mode excludes alchemists with a particular inventory tag and uses amounts in thousands. Stock and restocking intervals are not covered. Shared partial feature, not a full replacement or game test.",
            "AG 检查玩家交互及有限商人资金；God Mode 排除带特定库存标签的炼金商人，按千计算。此规则不涵盖商品或补货间隔。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCraft, GodMerchantPrices,
            "Normale Händlerpreise prozentual verändern.",
            "Adjust ordinary merchant prices by a percentage.",
            "按百分比调整普通商人价格。",
            "AG multipliziert den Händler-Preismodifikator mit einem gemeinsamen Faktor. God Mode skaliert normale Kauf- und Verkaufstransaktionen separat und bietet eine zusätzliche Basispreisoption. Die Preisberechnung und Werte müssen nicht übereinstimmen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG multiplies the merchant price modifier by a shared factor. God Mode scales normal buy and sell transactions independently and offers an additional base-price option. Price calculations and amounts need not match. Shared partial feature, not a full replacement or game test.",
            "AG 对商人价格修正使用统一倍率；God Mode 分别缩放普通买卖交易，并提供基础价格选项。计算和实际金额不一定相同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCraft, GodBlacksmith,
            "Runen und Glyphen beim Entfernen von Verbesserungen ins Spielerinventar zurückgeben.",
            "Return runes and glyphs to the player inventory when removing upgrades.",
            "移除强化时将符文和铭文返还玩家物品栏。",
            "Beide geben die zuvor ermittelten Verbesserungsgegenstände ins Inventar zurück. Unterschiedliche Gebühren und andere Arten der Entfernung bleiben unberührt. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both return the identified enhancement items to the inventory. Different fees and other removal methods are not covered. Shared partial feature, not a full replacement or game test.",
            "两者均将已识别的强化物品返还物品栏。不涵盖不同费用或其他移除方式。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCraft, GodDismantle,
            "Preis für das gewöhnliche Zerlegen beim Schmied auf null setzen.",
            "Set the price of ordinary dismantling at a smith to zero.",
            "将铁匠处普通分解价格设为零。",
            "Beide setzen den Einzel- und Stapelpreis im Schmiedemenü auf null. AG nullt zusätzlich den Aktionsparameter; God Mode verwendet den übergebenen Preis bei der Abrechnung. Sondermenüs sind nicht geprüft. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both zero the single and stack prices in the smith menu. AG also zeros the action parameter; God Mode uses the supplied price in settlement. Special menus are not verified. Shared partial feature, not a full replacement or game test.",
            "两者均将铁匠菜单的单件及堆叠价格归零。AG 还将操作参数归零；God Mode 按传入价格结算。未验证特殊菜单。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCraft, GodAddSockets,
            "Preis für das Hinzufügen eines normalen Ausrüstungssockels beim Schmied auf null setzen.",
            "Set the fee for adding an ordinary equipment socket at a smith to zero.",
            "将铁匠处添加普通装备插槽的费用设为零。",
            "Beide nullen den Menüpreis. AG nullt zusätzlich den Aktionsparameter; God Mode verwendet den übergebenen Preis beim Abbuchen. Kein Aufheben von Sockelgrenzen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both zero the menu price. AG also zeros the action parameter; God Mode uses the supplied price when charging. Socket limits are not removed by this feature. Shared partial feature, not a full replacement or game test.",
            "两者均将菜单价格归零。AG 还将操作参数归零；God Mode 按传入金额扣费。此功能不解除插槽上限。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCraft, GodRuneRemoval,
            "Preis für das gewöhnliche Entfernen von Ausrüstungsverbesserungen beim Schmied auf null setzen.",
            "Set the fee for ordinary equipment-upgrade removal at a smith to zero.",
            "将铁匠处普通装备强化移除费用设为零。",
            "Beide nullen den Menüpreis. AG nullt zusätzlich den Aktionsparameter; God Mode verwendet den übergebenen Preis beim Abbuchen. Das Zurückerhalten der Verbesserungen ist eine eigene Funktion. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both zero the menu price. AG also zeros the action parameter; God Mode uses the supplied price when charging. Returning upgrades is a separate feature. Shared partial feature, not a full replacement or game test.",
            "两者均将菜单价格归零。AG 还将操作参数归零；God Mode 按传入金额扣费。返还强化物品是独立功能。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCraft, MerchantPrices,
            "Normale Händlerpreise prozentual verändern.",
            "Adjust ordinary merchant prices by a percentage.",
            "按百分比调整普通商人价格。",
            "AG verwendet einen gemeinsamen Faktor; Customizable Merchant Prices 1.3 hat separate Faktoren je Warenkategorie und Kauf/Verkauf (10–190 %). Berechnung und Preise können abweichen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG uses a shared factor; Customizable Merchant Prices 1.3 uses separate factors per category and buy/sell (10–190%). Calculations and prices may differ. Shared partial feature, not a full replacement or game test.",
            "AG 使用统一倍率；Customizable Merchant Prices 1.3 按类别及买卖分别设置倍率（10–190%）。计算和价格可能不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(GodMerchantPrices, MerchantPrices,
            "Normale Händlerpreise prozentual verändern.",
            "Adjust ordinary merchant prices by a percentage.",
            "按百分比调整普通商人价格。",
            "Beide skalieren tatsächliche Kauf- und Verkaufszahlungen. Customizable Merchant Prices trennt zusätzlich Kategorien und erhält Verkaufssperren; God Mode hat andere Wertebereiche. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both scale actual purchase and sale payments. Customizable Merchant Prices also separates item categories and preserves sale restrictions; God Mode has different ranges. Shared partial feature, not a full replacement or game test.",
            "两者均缩放实际买卖金额。Customizable Merchant Prices 还按类别区分并保留交易限制；God Mode 的范围不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCraft, FreeDismantle,
            "Preis für das gewöhnliche Zerlegen beim Schmied auf null setzen.",
            "Set the price of ordinary dismantling at a smith to zero.",
            "将铁匠处普通分解价格设为零。",
            "Free Merchant Services hat einen eigenen Schalter für Zerlegen und setzt den jeweiligen Menüpreis auf null. AG nullt auch den Aktionsparameter. Andere Dienste sind nicht Teil dieser Regel. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Free Merchant Services has a separate toggle for dismantling and zeros the relevant menu price. AG also zeros the action parameter. Other services are not covered. Shared partial feature, not a full replacement or game test.",
            "Free Merchant Services 有分解的独立开关，将相应菜单价格归零。AG 还将操作参数归零。不涵盖其他服务。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(GodDismantle, FreeDismantle,
            "Preis für das gewöhnliche Zerlegen beim Schmied auf null setzen.",
            "Set the price of ordinary dismantling at a smith to zero.",
            "将铁匠处普通分解价格设为零。",
            "Free Merchant Services hat einen eigenen Schalter für Zerlegen und setzt den jeweiligen Menüpreis auf null. God Mode verwendet den übergebenen Preis bei der Abrechnung. Andere Dienste sind nicht Teil dieser Regel. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Free Merchant Services has a separate toggle for dismantling and zeros the relevant menu price. God Mode uses the supplied price in settlement. Other services are not covered. Shared partial feature, not a full replacement or game test.",
            "Free Merchant Services 有分解的独立开关，将相应菜单价格归零。God Mode 按传入金额结算。不涵盖其他服务。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCraft, FreeSockets,
            "Preis für das Hinzufügen eines normalen Ausrüstungssockels beim Schmied auf null setzen.",
            "Set the fee for adding an ordinary equipment socket at a smith to zero.",
            "将铁匠处添加普通装备插槽的费用设为零。",
            "Free Merchant Services hat einen eigenen Schalter für Sockel hinzufügen und setzt den jeweiligen Menüpreis auf null. AG nullt auch den Aktionsparameter. Andere Dienste sind nicht Teil dieser Regel. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Free Merchant Services has a separate toggle for adding sockets and zeros the relevant menu price. AG also zeros the action parameter. Other services are not covered. Shared partial feature, not a full replacement or game test.",
            "Free Merchant Services 有添加插槽的独立开关，将相应菜单价格归零。AG 还将操作参数归零。不涵盖其他服务。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(GodAddSockets, FreeSockets,
            "Preis für das Hinzufügen eines normalen Ausrüstungssockels beim Schmied auf null setzen.",
            "Set the fee for adding an ordinary equipment socket at a smith to zero.",
            "将铁匠处添加普通装备插槽的费用设为零。",
            "Free Merchant Services hat einen eigenen Schalter für Sockel hinzufügen und setzt den jeweiligen Menüpreis auf null. God Mode verwendet den übergebenen Preis bei der Abrechnung. Andere Dienste sind nicht Teil dieser Regel. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Free Merchant Services has a separate toggle for adding sockets and zeros the relevant menu price. God Mode uses the supplied price in settlement. Other services are not covered. Shared partial feature, not a full replacement or game test.",
            "Free Merchant Services 有添加插槽的独立开关，将相应菜单价格归零。God Mode 按传入金额结算。不涵盖其他服务。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCraft, FreeRemoval,
            "Preis für das gewöhnliche Entfernen von Ausrüstungsverbesserungen beim Schmied auf null setzen.",
            "Set the fee for ordinary equipment-upgrade removal at a smith to zero.",
            "将铁匠处普通装备强化移除费用设为零。",
            "Free Merchant Services hat einen eigenen Schalter für Verbesserungen entfernen und setzt den jeweiligen Menüpreis auf null. AG nullt auch den Aktionsparameter. Andere Dienste sind nicht Teil dieser Regel. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Free Merchant Services has a separate toggle for removing upgrades and zeros the relevant menu price. AG also zeros the action parameter. Other services are not covered. Shared partial feature, not a full replacement or game test.",
            "Free Merchant Services 有移除强化的独立开关，将相应菜单价格归零。AG 还将操作参数归零。不涵盖其他服务。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(GodRuneRemoval, FreeRemoval,
            "Preis für das gewöhnliche Entfernen von Ausrüstungsverbesserungen beim Schmied auf null setzen.",
            "Set the fee for ordinary equipment-upgrade removal at a smith to zero.",
            "将铁匠处普通装备强化移除费用设为零。",
            "Free Merchant Services hat einen eigenen Schalter für Verbesserungen entfernen und setzt den jeweiligen Menüpreis auf null. God Mode verwendet den übergebenen Preis bei der Abrechnung. Andere Dienste sind nicht Teil dieser Regel. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Free Merchant Services has a separate toggle for removing upgrades and zeros the relevant menu price. God Mode uses the supplied price in settlement. Other services are not covered. Shared partial feature, not a full replacement or game test.",
            "Free Merchant Services 有移除强化的独立开关，将相应菜单价格归零。God Mode 按传入金额结算。不涵盖其他服务。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgSellJunk, AutoSellJunk,
            "Gewöhnlichen aufgesammelten Schrott automatisch ohne Händlerbesuch gegen Kronen verkaufen.",
            "Automatically sell ordinary collected junk for crowns without visiting a merchant.",
            "自动出售拾取的普通杂物换取金币，无需拜访商人。",
            "AG verarbeitet Warteschlange und Inventarscan, Auto Sell Junk reagiert auf Inventarereignisse. Preisbasis, Filter und Schutzregeln unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG processes a queue and inventory scan; Auto Sell Junk reacts to inventory events. Price basis, filters and safeguards differ. Shared partial feature, not a full replacement or game test.",
            "AG 处理队列并扫描库存；Auto Sell Junk 响应库存事件。价格基础、筛选与保护规则不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgSellJunk, AutoSellJunk,
            "Gewöhnlichen aufgesammelten Schrott automatisch in Zerlegebestandteile umwandeln, ohne einen Schmied zu besuchen.",
            "Automatically convert ordinary collected junk into dismantling components without visiting a smith.",
            "自动将拾取的普通杂物分解成材料，无需拜访铁匠。",
            "AG zerlegt ohne Gebühr; Auto Sell Junk prüft Zerlegekosten und Mindestreserve und bietet einen dynamischen Modus. Nicht jeder Gegenstand wird zerlegt. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG dismantles without a fee; Auto Sell Junk checks dismantling costs and a cash reserve and offers a dynamic mode. Not every item is dismantled. Shared partial feature, not a full replacement or game test.",
            "AG 免费分解；Auto Sell Junk 检查分解费用和最低金币储备，并提供动态模式。并非所有物品均会分解。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(GodFunds, RichMerchants,
            "Händlergeld bei regulärer Initialisierung und der zeitgesteuerten Geldauffüllung erhöhen.",
            "Increase merchant funds during normal initialization and timed fund replenishment.",
            "提高普通商人的初始资金及定时补充资金。",
            "Moderately Rich Merchants verdoppelt Grundbeträge in den geprüften Pfaden und erhöht Kassenlimits; God Mode nutzt einen konfigurierbaren Faktor. Das Auffüllen auf einen Mindestbetrag beim Gespräch ist eine andere Funktion. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Moderately Rich Merchants doubles base amounts in the verified paths and raises caps; God Mode uses a configurable factor. Topping up to a minimum on conversation is a separate feature. Shared partial feature, not a full replacement or game test.",
            "Moderately Rich Merchants 在已验证流程中将基础金额翻倍并提高上限；God Mode 使用可配置倍率。交谈时补足最低金额是独立功能。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(GodFunds, RichMerchants,
            "Zeitgesteuerte Händlergeld-Auffüllung nach einem Spieltag ermöglichen.",
            "Enable timed merchant fund replenishment after one in-game day.",
            "允许商人资金在一个游戏日后定时补充。",
            "Moderately Rich Merchants setzt den Standard auf einen Tag; God Mode bietet eine einstellbare Gesprächsprüfung mit einem Tag als mögliche Einstellung. Das ist keine garantierte vollständige Kassenauffüllung. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Moderately Rich Merchants sets the default to one day; God Mode provides a configurable conversation-time check with one day as an option. This is not guaranteed full replenishment. Shared partial feature, not a full replacement or game test.",
            "Moderately Rich Merchants 将默认设为一天；God Mode 在交谈时检查可配置间隔，一天是可选值。不保证完全补满资金。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCraft, FreeRepair,
            "Gesamtgebühr der Sammelreparatur ausgerüsteter reparierbarer Gegenstände beim Schmied auf null setzen.",
            "Set the total bulk-repair fee for equipped repairable items at a smith to zero.",
            "将铁匠处已装备可修理物品的批量修理总费用设为零。",
            "AG nullt die Abfrage der Gesamtgebühr; Free Merchant Services ersetzt zusätzlich die tatsächliche Sammelreparatur und setzt deren Preisfaktor auf null. God Mode wird bewusst nicht gemeldet, weil er die Gebühr erneut berechnet. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG zeros the total-fee query; Free Merchant Services also replaces the actual bulk repair and zeros its price factor. God Mode is deliberately excluded because it recalculates the fee. Shared partial feature, not a full replacement or game test.",
            "AG 将总费用查询归零；Free Merchant Services 还替换实际批量修理并将价格倍率归零。God Mode 会重新计算费用，故不纳入。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgItems, NoLevelRequirements,
            "Geralts Ausrüstung ohne die normale Gegenstandsstufen-Anforderung anlegen.",
            "Equip Geralt's gear without the normal item-level requirement.",
            "杰洛特可无视通常的物品等级要求装备物品。",
            "No Level Requirements gibt bei der Stufenprüfung immer true zurück. Anzeige und Sonderprüfungen können sich unterscheiden. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "No Level Requirements always returns true for the level check. Display and special checks may differ. Shared partial feature, not a full replacement or game test.",
            "No Level Requirements 的等级检查始终返回 true。界面及特殊检查可能不同。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(GodEquip, NoLevelRequirements,
            "Geralts Ausrüstung ohne die normale Gegenstandsstufen-Anforderung anlegen.",
            "Equip Geralt's gear without the normal item-level requirement.",
            "杰洛特可无视通常的物品等级要求装备物品。",
            "No Level Requirements gibt bei der Stufenprüfung immer true zurück. Anzeige und Sonderprüfungen können sich unterscheiden. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "No Level Requirements always returns true for the level check. Display and special checks may differ. Shared partial feature, not a full replacement or game test.",
            "No Level Requirements 的等级检查始终返回 true。界面及特殊检查可能不同。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(QolEquip, NoLevelRequirements,
            "Geralts Ausrüstung ohne die normale Gegenstandsstufen-Anforderung anlegen.",
            "Equip Geralt's gear without the normal item-level requirement.",
            "杰洛特可无视通常的物品等级要求装备物品。",
            "No Level Requirements gibt bei der Stufenprüfung immer true zurück. Anzeige und Sonderprüfungen können sich unterscheiden. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "No Level Requirements always returns true for the level check. Display and special checks may differ. Shared partial feature, not a full replacement or game test.",
            "No Level Requirements 的等级检查始终返回 true。界面及特殊检查可能不同。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgAutoLevel, LevelingGear,
            "Automatisch zu niedrigstufige ausgerüstete Schwerter und Rüstung beim Stufenaufstieg an Geralts Stufe anpassen.",
            "Automatically scale underleveled equipped swords and armor up to Geralt's level on level-up.",
            "杰洛特升级时自动将等级偏低的已装备剑和护甲提升至其等级。",
            "Almighty Geralt wertet kostenlos bis zum Ziellevel (einstellbarer Abstand) auf; Leveling Gear bietet zusätzliche Filter, Kosten- und Abwertungsoptionen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Almighty Geralt upgrades for free to a target level (adjustable offset); Leveling Gear offers additional filters, costs and downscaling options. Shared partial feature, not a full replacement or game test.",
            "Almighty Geralt 免费提升至目标等级（可设等级差）；Leveling Gear 另有筛选、费用及降级选项。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgAutoLevel, LevelingGear,
            "Automatisch zu niedrigstufige Schwerter und Rüstung beim Anlegen an Geralts Stufe anpassen.",
            "Automatically scale underleveled swords and armor up to Geralt's level when equipped.",
            "装备等级偏低的剑和护甲时自动提升至杰洛特等级。",
            "Almighty Geralt wertet kostenlos bis zum Ziellevel (einstellbarer Abstand) auf; Leveling Gear bietet zusätzliche Filter, Kosten- und Abwertungsoptionen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Almighty Geralt upgrades for free to a target level (adjustable offset); Leveling Gear offers additional filters, costs and downscaling options. Shared partial feature, not a full replacement or game test.",
            "Almighty Geralt 免费提升至目标等级（可设等级差）；Leveling Gear 另有筛选、费用及降级选项。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgAutoLevel, LevelingGear,
            "Automatisch zu niedrigstufige Schwerter und Rüstung in normalen Beutebehältern an Geralts Stufe anpassen.",
            "Automatically scale underleveled swords and armor in ordinary loot containers up to Geralt's level.",
            "自动将普通战利品容器中等级偏低的剑和护甲提升至杰洛特等级。",
            "Almighty Geralt wertet kostenlos bis zum Ziellevel (einstellbarer Abstand) auf; Leveling Gear bietet zusätzliche Filter, Kosten- und Abwertungsoptionen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Almighty Geralt upgrades for free to a target level (adjustable offset); Leveling Gear offers additional filters, costs and downscaling options. Shared partial feature, not a full replacement or game test.",
            "Almighty Geralt 免费提升至目标等级（可设等级差）；Leveling Gear 另有筛选、费用及降级选项。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(QolUnbreakable, DurabilityControl,
            "Normalen Haltbarkeitsverlust an Geralts ausgerüsteten Waffen und Rüstung im Kampf verhindern.",
            "Prevent normal combat wear on Geralt's equipped weapons and armor.",
            "防止杰洛特已装备武器和护甲在战斗中的常规耐久度损耗。",
            "Witcher's Quality of Life setzt bei einer Verringerung die Haltbarkeit auf Maximum. Durability Control erreicht dies bei 0 % Verlust und repariert zusätzlich regelmäßig. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Witcher's Quality of Life restores maximum durability when wear is requested. Durability Control does so at 0% loss and also repairs periodically. Shared partial feature, not a full replacement or game test.",
            "Witcher's Quality of Life 在耐久度降低时恢复至最大值。Durability Control 在损耗为 0% 时达到相同效果并定时修复。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(QolUnbreakable, UnbreakableGear,
            "Normalen Haltbarkeitsverlust an Geralts ausgerüsteten Waffen und Rüstung im Kampf verhindern.",
            "Prevent normal combat wear on Geralt's equipped weapons and armor.",
            "防止杰洛特已装备武器和护甲在战斗中的常规耐久度损耗。",
            "Unbreakable Weapons and Armor überspringt den normalen Verschleißpfad; Witcher's Quality of Life setzt bei einer Verringerung die Haltbarkeit auf Maximum. Keine Gleichsetzung mit automatischer Reparatur bereits beschädigter Ausrüstung. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Unbreakable Weapons and Armor skips the normal wear path; Witcher's Quality of Life restores maximum durability when wear is requested. This is not equivalent to automatic repair of already damaged gear. Shared partial feature, not a full replacement or game test.",
            "Unbreakable Weapons and Armor 跳过常规损耗流程；Witcher's Quality of Life 在耐久度降低时恢复至最大值。不等于自动修复已损坏装备。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(DurabilityControl, UnbreakableGear,
            "Normalen Haltbarkeitsverlust an Geralts ausgerüsteten Waffen und Rüstung im Kampf verhindern.",
            "Prevent normal combat wear on Geralt's equipped weapons and armor.",
            "防止杰洛特已装备武器和护甲在战斗中的常规耐久度损耗。",
            "Unbreakable Weapons and Armor überspringt den normalen Verschleißpfad; Durability Control verhindert Verlust bei 0 % und repariert zusätzlich regelmäßig. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Unbreakable Weapons and Armor skips the normal wear path; Durability Control prevents loss at 0% and also repairs periodically. Shared partial feature, not a full replacement or game test.",
            "Unbreakable Weapons and Armor 跳过常规损耗流程；Durability Control 在损耗为 0% 时防止损耗并定时修复。仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCharacter, KeepBuffs8811,
            "Positive zeitbegrenzte Trank- und Nahrungseffekte bei der Meditation ohne Abzug der Meditationszeit behalten.",
            "Keep positive timed potion and food effects through meditation without subtracting meditation time.",
            "冥想时保留限时的正面药水和食物效果，不扣减冥想时间。",
            "Almighty Geralt entfernt negative Effekte weiterhin; der Vergleich gilt nur für positive Effekte. Die Runenwort-Sonderbehandlung kann abweichen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Almighty Geralt still removes negative effects; overlap is limited to positive effects. Runeword handling can differ. Shared partial feature, not a full replacement or game test.",
            "Almighty Geralt 仍移除负面效果；仅正面效果重合。符文之语的特殊处理可能不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCharacter, KeepBuffs13010,
            "Positive zeitbegrenzte Trank- und Nahrungseffekte bei der Meditation ohne Abzug der Meditationszeit behalten.",
            "Keep positive timed potion and food effects through meditation without subtracting meditation time.",
            "冥想时保留限时的正面药水和食物效果，不扣减冥想时间。",
            "Bei Keep Buffs V2 gilt dies für „alle Buffs behalten“ ohne Zeitabzug. AG entfernt negative Effekte; V2 kann sie behalten und bietet weitere Zeit-/Heiloptionen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "In Keep Buffs V2 this applies to keep-all mode without time deduction. AG removes negative effects; V2 can retain them and offers additional duration/healing options. Shared partial feature, not a full replacement or game test.",
            "Keep Buffs V2 在保留所有效果且不扣减时间的模式下重合。AG 移除负面效果；V2 可保留它们并提供其他时长及治疗选项。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(KeepBuffs8811, KeepBuffs13010,
            "Positive zeitbegrenzte Trank- und Nahrungseffekte bei der Meditation ohne Abzug der Meditationszeit behalten.",
            "Keep positive timed potion and food effects through meditation without subtracting meditation time.",
            "冥想时保留限时的正面药水和食物效果，不扣减冥想时间。",
            "8811 lässt die Zeitsimulation aus; V2 bietet den entsprechenden Modus neben weiteren Zeit- und Heiloptionen sowie einer Runenwort-Sonderbehandlung. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "8811 skips buff-time simulation; V2 provides the matching mode alongside other duration/healing options and special runeword handling. Shared partial feature, not a full replacement or game test.",
            "8811 跳过效果时间模拟；V2 提供相应模式，同时具有其他时长、治疗及符文之语特殊处理选项。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgSignIntensity, StrData,
            "Die Intensität von Hexerzeichen erhöhen.",
            "Increase Witcher sign intensity.",
            "提高法印强度。",
            "AG erhöht die Gesamtzeichenintensität; Signs Tweaks stellt positive Boni pro Zeichen bereit. Nicht dieselbe Einstellung. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG raises total sign intensity; Signs Tweaks provides positive bonuses per sign. The controls differ. Shared partial feature, not a full replacement or game test.",
            "AG 提高总法印强度；Signs Tweaks 为每种法印提供正向加成。设置方式不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgMarker, StrAxii,
            "Axii-Dialogoptionen ohne erlernte Täuschung-Fähigkeit freischalten.",
            "Unlock Axii dialogue choices without learning Delusion.",
            "无需学习迷惑技能即可解锁亚克西对话选项。",
            "AG gibt Axii-Stufe 4 zurück; Signs Tweaks hebt in seinem Immer-Modus die Dialogprüfung auf. Andere Dialogbedingungen können abweichen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG returns Axii level 4; Signs Tweaks bypasses the dialogue check in its always-available mode. Other dialogue conditions may differ. Shared partial feature, not a full replacement or game test.",
            "AG 返回亚克西等级 4；Signs Tweaks 在始终可用模式下绕过对话检查。其他对话条件可能不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgSignPower15, StrDiminish,
            "Keine abgeschwächte Wirkung durch wiederholtes Aard und Igni beim normalen Kampf.",
            "Remove diminishing returns from repeated Aard and Igni in normal combat.",
            "取消普通战斗中重复使用阿尔德和伊格尼的效果递减。",
            "Beide setzen die Registrierungsstufe für wiederholte Zeichen auf 1. Signs Tweaks greift zusätzlich beim Abruf der Aard-Stufe ein. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both set the repeated-sign registration tier to 1. Signs Tweaks also hooks the Aard-tier query. Shared partial feature, not a full replacement or game test.",
            "两者均将重复法印登记等级设为 1；Signs Tweaks 还拦截阿尔德等级查询。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgSignPower15, StrYrden,
            "Wirkungsradius des normalen Yrden-Kreises vergrößern.",
            "Increase the radius of the normal Yrden circle.",
            "扩大普通亚登法阵的作用半径。",
            "AG ändert Zeichenwerte mit Multiplikatoren, Signs Tweaks mit eigenen Zeichenreglern. Wertebereiche, Zusatzoptionen und Berechnungswege unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG modifies sign values with multipliers; Signs Tweaks uses individual sign controls. Ranges, extra options and calculation paths differ. Shared partial feature, not a full replacement or game test.",
            "AG 使用倍率调整法印属性，Signs Tweaks 提供独立法印设置；范围、额外选项及计算路径不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgSignPower15, StrData,
            "Wirkungsdauer von Yrden verlängern.",
            "Extend Yrden duration.",
            "延长亚登持续时间。",
            "AG ändert Zeichenwerte mit Multiplikatoren, Signs Tweaks mit eigenen Zeichenreglern. Wertebereiche, Zusatzoptionen und Berechnungswege unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG modifies sign values with multipliers; Signs Tweaks uses individual sign controls. Ranges, extra options and calculation paths differ. Shared partial feature, not a full replacement or game test.",
            "AG 使用倍率调整法印属性，Signs Tweaks 提供独立法印设置；范围、额外选项及计算路径不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgSignPower15, StrData,
            "Anzahl der Ladungen der alternativen Yrden-Falle erhöhen.",
            "Increase the number of charges of the alternate Yrden trap.",
            "增加替代亚登陷阱的充能次数。",
            "AG ändert Zeichenwerte mit Multiplikatoren, Signs Tweaks mit eigenen Zeichenreglern. Wertebereiche, Zusatzoptionen und Berechnungswege unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG modifies sign values with multipliers; Signs Tweaks uses individual sign controls. Ranges, extra options and calculation paths differ. Shared partial feature, not a full replacement or game test.",
            "AG 使用倍率调整法印属性，Signs Tweaks 提供独立法印设置；范围、额外选项及计算路径不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCombat15, StrData,
            "Verlängerbare Dauer des normalen Quen-Schildes.",
            "Extend the duration of the normal Quen shield.",
            "延长普通昆恩护盾的持续时间。",
            "AG ändert Zeichenwerte mit Multiplikatoren, Signs Tweaks mit eigenen Zeichenreglern. Wertebereiche, Zusatzoptionen und Berechnungswege unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG modifies sign values with multipliers; Signs Tweaks uses individual sign controls. Ranges, extra options and calculation paths differ. Shared partial feature, not a full replacement or game test.",
            "AG 使用倍率调整法印属性，Signs Tweaks 提供独立法印设置；范围、额外选项及计算路径不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCombat15, GodQuenDuration,
            "Verlängerbare Dauer des normalen Quen-Schildes.",
            "Extend the duration of the normal Quen shield.",
            "延长普通昆恩护盾的持续时间。",
            "God Mode setzt die Dauer in Sekunden direkt; die andere Mod bietet einen eigenen Zeitregler. Kein Versprechen eines unzerstörbaren Schilds. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "God Mode sets duration directly in seconds; the other mod has its own duration control. This does not imply an unbreakable shield. Shared partial feature, not a full replacement or game test.",
            "God Mode 直接设置秒数，另一模组有自己的时长设置。不代表护盾不会破裂。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(StrData, GodQuenDuration,
            "Verlängerbare Dauer des normalen Quen-Schildes.",
            "Extend the duration of the normal Quen shield.",
            "延长普通昆恩护盾的持续时间。",
            "God Mode setzt die Dauer in Sekunden direkt; die andere Mod bietet einen eigenen Zeitregler. Kein Versprechen eines unzerstörbaren Schilds. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "God Mode sets duration directly in seconds; the other mod has its own duration control. This does not imply an unbreakable shield. Shared partial feature, not a full replacement or game test.",
            "God Mode 直接设置秒数，另一模组有自己的时长设置。不代表护盾不会破裂。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCombat15, StrAard,
            "Einstellbarer direkter Aard-Schaden.",
            "Adjustable direct Aard damage.",
            "可调节阿尔德直接伤害。",
            "AG skaliert den berechneten Schaden, Signs Tweaks verwendet zeichenabhängige Schadensregler. Die Schadensformeln und Sonderfälle können abweichen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG scales calculated damage; Signs Tweaks uses sign-specific damage controls. Damage formulas and special cases may differ. Shared partial feature, not a full replacement or game test.",
            "AG 缩放计算后的伤害；Signs Tweaks 使用每种法印的伤害设置。公式和特殊情况可能不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCombat15, StrData,
            "Einstellbarer direkter Igni-Schaden.",
            "Adjustable direct Igni damage.",
            "可调节伊格尼直接伤害。",
            "AG skaliert den berechneten Schaden, Signs Tweaks verwendet zeichenabhängige Schadensregler. Die Schadensformeln und Sonderfälle können abweichen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG scales calculated damage; Signs Tweaks uses sign-specific damage controls. Damage formulas and special cases may differ. Shared partial feature, not a full replacement or game test.",
            "AG 缩放计算后的伤害；Signs Tweaks 使用每种法印的伤害设置。公式和特殊情况可能不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCombat15, StrData,
            "Einstellbarer Schaden der alternativen Yrden-Falle.",
            "Adjustable damage of the alternate Yrden trap.",
            "可调节替代亚登陷阱伤害。",
            "AG skaliert den berechneten Schaden, Signs Tweaks verwendet zeichenabhängige Schadensregler. Die Schadensformeln und Sonderfälle können abweichen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG scales calculated damage; Signs Tweaks uses sign-specific damage controls. Damage formulas and special cases may differ. Shared partial feature, not a full replacement or game test.",
            "AG 缩放计算后的伤害；Signs Tweaks 使用每种法印的伤害设置。公式和特殊情况可能不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgAutoQuen, StrAutoQuen,
            "Quen automatisch im Kampf erneuern, wenn kein Schild aktiv ist.",
            "Automatically renew Quen in combat when no shield is active.",
            "战斗中无护盾时自动重新施放昆恩。",
            "AG erzeugt das Zeichen direkt, Signs Tweaks bietet normale Zeichenanwendung oder Schildwiederherstellung. Wartezeiten, Kosten und Sicherheitsbedingungen unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG creates the sign directly; Signs Tweaks offers a normal cast or shield restoration. Timing, cost and safety checks differ. Shared partial feature, not a full replacement or game test.",
            "AG 直接创建法印，Signs Tweaks 提供普通施法或护盾恢复。等待时间、费用及安全检查不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCombat15, CtrDamage,
            "Einstellbarer Schaden gewöhnlicher Schwerttreffer.",
            "Adjustable damage of ordinary sword hits.",
            "可调节普通剑击伤害。",
            "Beide skalieren berechneten Schaden. AG teilt nach Quelle und Zielkategorie auf, Combat Tweaks nutzt eigene Kombinationen aus Trefferart und Gegnergruppe; Sonderfälle und Wertebereiche unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both scale calculated damage. AG separates source and target categories; Combat Tweaks uses its own combinations of hit type and enemy group. Special cases and ranges differ. Shared partial feature, not a full replacement or game test.",
            "两者均缩放计算后的伤害；AG 区分来源与目标类型，Combat Tweaks 使用自己的命中类型和敌人分组组合。特殊情况及范围不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCombat15, CtrDamage,
            "Einstellbarer Schaden gewöhnlicher Fausttreffer.",
            "Adjustable damage of ordinary fist hits.",
            "可调节普通拳击伤害。",
            "Beide skalieren berechneten Schaden. AG teilt nach Quelle und Zielkategorie auf, Combat Tweaks nutzt eigene Kombinationen aus Trefferart und Gegnergruppe; Sonderfälle und Wertebereiche unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both scale calculated damage. AG separates source and target categories; Combat Tweaks uses its own combinations of hit type and enemy group. Special cases and ranges differ. Shared partial feature, not a full replacement or game test.",
            "两者均缩放计算后的伤害；AG 区分来源与目标类型，Combat Tweaks 使用自己的命中类型和敌人分组组合。特殊情况及范围不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCombat15, CtrDamage,
            "Einstellbarer Schaden von Armbrustbolzen.",
            "Adjustable crossbow bolt damage.",
            "可调节弩箭伤害。",
            "Beide skalieren berechneten Schaden. AG teilt nach Quelle und Zielkategorie auf, Combat Tweaks nutzt eigene Kombinationen aus Trefferart und Gegnergruppe; Sonderfälle und Wertebereiche unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both scale calculated damage. AG separates source and target categories; Combat Tweaks uses its own combinations of hit type and enemy group. Special cases and ranges differ. Shared partial feature, not a full replacement or game test.",
            "两者均缩放计算后的伤害；AG 区分来源与目标类型，Combat Tweaks 使用自己的命中类型和敌人分组组合。特殊情况及范围不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCombat15, CtrDamage,
            "Einstellbarer direkter Bombenschaden.",
            "Adjustable direct bomb damage.",
            "可调节炸弹直接伤害。",
            "Beide skalieren berechneten Schaden. AG teilt nach Quelle und Zielkategorie auf, Combat Tweaks nutzt eigene Kombinationen aus Trefferart und Gegnergruppe; Sonderfälle und Wertebereiche unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both scale calculated damage. AG separates source and target categories; Combat Tweaks uses its own combinations of hit type and enemy group. Special cases and ranges differ. Shared partial feature, not a full replacement or game test.",
            "两者均缩放计算后的伤害；AG 区分来源与目标类型，Combat Tweaks 使用自己的命中类型和敌人分组组合。特殊情况及范围不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCombat15, CtrDamage,
            "Einstellbarer Schaden über Zeit durch gewöhnliches Brennen, Gift und Blutung (außer Zeichen-Sonderfällen).",
            "Adjustable damage over time from ordinary burning, poison and bleeding (excluding sign-specific cases).",
            "可调节普通燃烧、中毒及流血的持续伤害（法印特殊情况除外）。",
            "Beide skalieren berechneten Schaden. AG teilt nach Quelle und Zielkategorie auf, Combat Tweaks nutzt eigene Kombinationen aus Trefferart und Gegnergruppe; Sonderfälle und Wertebereiche unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both scale calculated damage. AG separates source and target categories; Combat Tweaks uses its own combinations of hit type and enemy group. Special cases and ranges differ. Shared partial feature, not a full replacement or game test.",
            "两者均缩放计算后的伤害；AG 区分来源与目标类型，Combat Tweaks 使用自己的命中类型和敌人分组组合。特殊情况及范围不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCombat15, CtrDamage,
            "Einstellbarer Schaden kritischer gewöhnlicher Treffer.",
            "Adjustable damage of ordinary critical hits.",
            "可调节普通暴击伤害。",
            "Beide skalieren berechneten Schaden. AG teilt nach Quelle und Zielkategorie auf, Combat Tweaks nutzt eigene Kombinationen aus Trefferart und Gegnergruppe; Sonderfälle und Wertebereiche unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both scale calculated damage. AG separates source and target categories; Combat Tweaks uses its own combinations of hit type and enemy group. Special cases and ranges differ. Shared partial feature, not a full replacement or game test.",
            "两者均缩放计算后的伤害；AG 区分来源与目标类型，Combat Tweaks 使用自己的命中类型和敌人分组组合。特殊情况及范围不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCombat15, CtrDamage,
            "Einstellbarer Schaden, den Geralt durch Angriffe menschlicher Gegner erleidet.",
            "Adjustable damage Geralt takes from attacks by human enemies.",
            "可调节人类敌人攻击杰洛特造成的伤害。",
            "Beide skalieren berechneten Schaden. AG teilt nach Quelle und Zielkategorie auf, Combat Tweaks nutzt eigene Kombinationen aus Trefferart und Gegnergruppe; Sonderfälle und Wertebereiche unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both scale calculated damage. AG separates source and target categories; Combat Tweaks uses its own combinations of hit type and enemy group. Special cases and ranges differ. Shared partial feature, not a full replacement or game test.",
            "两者均缩放计算后的伤害；AG 区分来源与目标类型，Combat Tweaks 使用自己的命中类型和敌人分组组合。特殊情况及范围不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCombat15, CtrDamage,
            "Einstellbarer Schaden, den Geralt durch Angriffe gewöhnlicher Monster erleidet.",
            "Adjustable damage Geralt takes from ordinary monster attacks.",
            "可调节普通怪物攻击杰洛特造成的伤害。",
            "Beide skalieren berechneten Schaden. AG teilt nach Quelle und Zielkategorie auf, Combat Tweaks nutzt eigene Kombinationen aus Trefferart und Gegnergruppe; Sonderfälle und Wertebereiche unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both scale calculated damage. AG separates source and target categories; Combat Tweaks uses its own combinations of hit type and enemy group. Special cases and ranges differ. Shared partial feature, not a full replacement or game test.",
            "两者均缩放计算后的伤害；AG 区分来源与目标类型，Combat Tweaks 使用自己的命中类型和敌人分组组合。特殊情况及范围不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCombat15, CtrFinisher,
            "Chance für Finisher-Animationen bei geeigneten menschlichen Gegnern erhöhen.",
            "Increase the chance of finisher animations on eligible human enemies.",
            "提高符合条件的人类敌人终结动画的触发概率。",
            "Beide verwenden den Finisher-Prüfpfad mit erzwungenem Treffer der Zufallsprüfung. Kampf-, Animations- und Sonderbedingungen unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both use the finisher check with a forced successful probability roll. Combat, animation and special conditions differ. Shared partial feature, not a full replacement or game test.",
            "两者均通过强制成功的概率判定进入终结检查；战斗、动画及特殊条件不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgCombat15, CtrDismember,
            "Chance für Zerteilungsanimationen bei geeigneten tödlichen Schwerttreffern einstellen.",
            "Adjust the chance of dismemberment animations on eligible lethal sword hits.",
            "调整符合条件的致命剑击触发肢解动画的概率。",
            "Beide setzen die erzwungene Chance im Reaktions-/Prüfpfad. Combat Tweaks hat zusätzliche Gegnerfilter und Ausnahmen für kritische Treffer. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Both set the forced chance in reaction/check paths. Combat Tweaks has additional enemy filters and critical-hit exceptions. Shared partial feature, not a full replacement or game test.",
            "两者均在反应或检查流程中设置强制概率；Combat Tweaks 另有敌人筛选和暴击例外。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgMarker, AlwaysFullExp,
            "Quest-Erfahrung ohne Stufenabzug bei gewöhnlichen Quests (vor Spielende).",
            "Quest experience without level-difference penalties for ordinary quests (before game completion).",
            "普通任务经验不受等级差惩罚（通关前）。",
            "AG setzt die Belohnungsstufe auf 0; Always Full Exp setzt den XP-Faktor auf 1.0, auch in weiteren Situationen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG sets reward level to 0; Always Full Exp sets the XP factor to 1.0, including in additional situations. Shared partial feature, not a full replacement or game test.",
            "AG 将奖励等级设为 0；Always Full Exp 将经验系数设为 1.0，且覆盖更多情况。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgMarker, GodQuestXP,
            "Quest-Erfahrung ohne Stufenabzug bei gewöhnlichen Quests (vor Spielende).",
            "Quest experience without level-difference penalties for ordinary quests (before game completion).",
            "普通任务经验不受等级差惩罚（通关前）。",
            "AG setzt die Belohnungsstufe auf 0; God Mode bietet einen Voll-XP-Modus mit zusätzlicher DLC- und Schwierigkeitslogik. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG sets reward level to 0; God Mode has a full-XP mode with additional DLC and difficulty logic. Shared partial feature, not a full replacement or game test.",
            "AG 将奖励等级设为 0；God Mode 提供完整经验模式及额外 DLC 和难度逻辑。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AlwaysFullExp, GodQuestXP,
            "Quest-Erfahrung ohne Stufenabzug bei gewöhnlichen Quests (vor Spielende).",
            "Quest experience without level-difference penalties for ordinary quests (before game completion).",
            "普通任务经验不受等级差惩罚（通关前）。",
            "Always Full Exp setzt den XP-Faktor auf 1.0; God Mode bietet mehrere Modi und zusätzliche DLC-Faktoren. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Always Full Exp sets the XP factor to 1.0; God Mode offers multiple modes and additional DLC factors. Shared partial feature, not a full replacement or game test.",
            "Always Full Exp 将经验系数设为 1.0；God Mode 提供多种模式及额外 DLC 系数。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgMarker, SetXp,
            "Einstellbarer Multiplikator für Quest-Erfahrungspunkte.",
            "Adjustable multiplier for quest experience points.",
            "可调节任务经验倍率。",
            "AG skaliert die Questbelohnung vor der Spielberechnung; Set XP Multiplier skaliert die vergebenen XP danach und betrifft auch andere XP-Quellen. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG scales quest rewards before game calculations; Set XP Multiplier scales the granted XP afterwards and also affects other sources. Shared partial feature, not a full replacement or game test.",
            "AG 在游戏计算前缩放任务奖励；Set XP Multiplier 在发放时缩放经验，也影响其他来源。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgMarker, GodQuestXP,
            "Einstellbarer Multiplikator für Quest-Erfahrungspunkte.",
            "Adjustable multiplier for quest experience points.",
            "可调节任务经验倍率。",
            "AG skaliert die Questbelohnung; God Mode skaliert den XP-Faktor. Rundung und Sonderfälle unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG scales the quest reward; God Mode scales the XP factor. Rounding and exceptions differ. Shared partial feature, not a full replacement or game test.",
            "AG 缩放任务奖励；God Mode 缩放经验系数。舍入和例外不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(SetXp, GodQuestXP,
            "Einstellbarer Multiplikator für Quest-Erfahrungspunkte.",
            "Adjustable multiplier for quest experience points.",
            "可调节任务经验倍率。",
            "Set XP Multiplier skaliert alle vergebenen XP; God Mode verwendet einen eigenen Quest-XP-Faktor. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Set XP Multiplier scales all granted XP; God Mode uses a separate quest XP factor. Shared partial feature, not a full replacement or game test.",
            "Set XP Multiplier 缩放所有发放的经验；God Mode 使用独立任务经验系数。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgMarker, SetXp,
            "Einstellbarer Multiplikator für Erfahrungspunkte aus Gegnerbesiegen.",
            "Adjustable multiplier for XP earned from defeating enemies.",
            "可调节击败敌人获得的经验倍率。",
            "AG skaliert den globalen Kampf-XP-Faktor; Set XP Multiplier skaliert bereits berechnete XP. Rundung und Grenzfälle unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG scales the global combat XP factor; Set XP Multiplier scales already calculated XP. Rounding and edge cases differ. Shared partial feature, not a full replacement or game test.",
            "AG 缩放全局战斗经验系数；Set XP Multiplier 缩放已计算经验。舍入和边界情况不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgMarker, GodKillXP,
            "Einstellbarer Multiplikator für Erfahrungspunkte aus Gegnerbesiegen.",
            "Adjustable multiplier for XP earned from defeating enemies.",
            "可调节击败敌人获得的经验倍率。",
            "AG skaliert den globalen Kampf-XP-Faktor; God Mode skaliert die eigene Gegner-XP-Berechnung. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG scales the global combat XP factor; God Mode scales its own enemy XP calculation. Shared partial feature, not a full replacement or game test.",
            "AG 缩放全局战斗经验系数；God Mode 缩放自身的敌人经验计算。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(SetXp, GodKillXP,
            "Einstellbarer Multiplikator für Erfahrungspunkte aus Gegnerbesiegen.",
            "Adjustable multiplier for XP earned from defeating enemies.",
            "可调节击败敌人获得的经验倍率。",
            "Set XP Multiplier skaliert die vergebenen XP allgemein; God Mode skaliert die Gegner-XP separat. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Set XP Multiplier scales granted XP generally; God Mode scales enemy XP separately. Shared partial feature, not a full replacement or game test.",
            "Set XP Multiplier 全局缩放发放的经验；God Mode 单独缩放敌人经验。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgMarker, SetSkillPoints,
            "Anzahl der Fähigkeitspunkte bei regulärem Stufenaufstieg erhöhen.",
            "Increase the number of skill points awarded at normal level-up.",
            "增加正常升级时获得的技能点。",
            "AG vergibt Zusatzpunkte zur regulären Belohnung; Set Skill Points Per Level ersetzt die Anzahl und erlaubt auch 0. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG adds extra points to the normal award; Set Skill Points Per Level replaces the amount and also allows zero. Shared partial feature, not a full replacement or game test.",
            "AG 在正常奖励之外增加点数；Set Skill Points Per Level 替换数量并允许设为零。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgMarker, GodSkillPoints,
            "Anzahl der Fähigkeitspunkte bei regulärem Stufenaufstieg erhöhen.",
            "Increase the number of skill points awarded at normal level-up.",
            "增加正常升级时获得的技能点。",
            "AG vergibt Zusatzpunkte; God Mode bietet Zusatzpunkte oder einen festen Gesamtwert. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG adds bonus points; God Mode offers bonus points or a fixed total. Shared partial feature, not a full replacement or game test.",
            "AG 增加额外点数；God Mode 提供额外点数或固定总数。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(SetSkillPoints, GodSkillPoints,
            "Anzahl der Fähigkeitspunkte bei regulärem Stufenaufstieg erhöhen.",
            "Increase the number of skill points awarded at normal level-up.",
            "增加正常升级时获得的技能点。",
            "Set Skill Points Per Level ersetzt die reguläre Anzahl; God Mode bietet feste Gesamtwerte oder Zusatzpunkte. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "Set Skill Points Per Level replaces the normal amount; God Mode offers fixed totals or bonus points. Shared partial feature, not a full replacement or game test.",
            "Set Skill Points Per Level 替换正常数量；God Mode 提供固定总数或额外点数。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgMarker, PerksGeneral,
            "Erlernte, nicht gesperrte allgemeine Fähigkeiten ohne belegten Fertigkeitsplatz aktivieren (z. B. Schultechniken).",
            "Activate learned, unblocked general skills without occupying a skill slot (e.g. school techniques).",
            "无需占用技能槽即可激活已学且未被锁定的通用技能（例如学派技巧）。",
            "AG aktiviert virtuell auch weitere Kategorien und erlaubt ein Limit; die geprüfte General-skills-Variante verwendet eine feste Liste allgemeiner Fähigkeiten. Speicherstand- und Effektverwaltung unterscheiden sich. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG also virtually activates other categories and allows a limit; the verified General-skills variant uses a fixed list of general skills. Save and effect handling differ. Shared partial feature, not a full replacement or game test.",
            "AG 也可虚拟激活其他类别并设定上限；已验证的 General skills 版本使用固定通用技能列表。存档和效果管理不同。 仅为共同的部分功能，不代表完全替代或游戏测试。"),
        new(AgMarker, GodSkillCost,
            "Beim regulären Erlernen oder Aufwerten von Fähigkeiten keine Fähigkeitspunkte verbrauchen.",
            "Prevent spending skill points when normally learning or upgrading skills.",
            "正常学习或升级技能时不消耗技能点。",
            "AG unterbindet das Ausgeben von Fähigkeitspunkten generell und zeigt mindestens 99 freie Punkte; God Mode überspringt den Abzug im Lernpfad. Andere Voraussetzungen und Mutationen werden nicht gleichgesetzt. Gemeinsame Teilfunktion, kein vollständiger Ersatz oder Spieltest.",
            "AG prevents skill-point spending generally and displays at least 99 free points; God Mode skips the deduction in the learning path. Other requirements and mutations are not equated. Shared partial feature, not a full replacement or game test.",
            "AG 通常阻止消耗技能点并显示至少 99 个可用点；God Mode 在学习流程中跳过扣除。其他要求和突变不视为等同。 仅为共同的部分功能，不代表完全替代或游戏测试。")
    ];
    internal static int RadarRuleCount => VerifiedRadarRules.Length;

    private static string RadarSource(long id) => $"https://www.nexusmods.com/witcher3/mods/{id}";
    private static bool ValidProof(string? value) => value is { Length: 64 } && value.All(Uri.IsHexDigit);
    private static bool SameProof(string? actual, string expected) =>
        ValidProof(expected) && string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
    private static string? ProofFolder(RadarFile file)
    {
        var parts = file.Path.Split('/');
        return parts.Length >= 4 && IgnoreCase.Equals(parts[0], "mods") && IsModFolder(parts[1])
            ? parts[1] : null;
    }
    private static bool ValidVariant(RadarVariant v) =>
        v.NexusId > 0 && !string.IsNullOrWhiteSpace(v.Version) &&
        v.Files.Length > 0 && v.Files.Any(f => ProofFolder(f) is not null) &&
        v.Files.All(f => ValidProof(f.Sha256));
    private static bool IdentityCompatible(ModRow row, RadarVariant v) =>
        (string.IsNullOrWhiteSpace(row.Nexus) ||
            row.NexusPage?.AbsolutePath == $"/witcher3/mods/{v.NexusId}") &&
        (string.IsNullOrWhiteSpace(row.Version) ||
            string.Equals(row.Version,v.Version,StringComparison.Ordinal));

    // Missing metadata on manually installed mods must not hide an exact match.
    // The full verified capability fingerprint and expected folder are required;
    // contradictory IDs/versions always disqualify the match.
    private static string Label(ModRow row, RadarVariant v)
    {
        var name = v.Name ?? row.DisplayName;
        return row.NexusPage?.AbsolutePath == $"/witcher3/mods/{v.NexusId}" && row.Version == v.Version
            ? $"{name} ({v.Version})"
            : $"{name} ({L("Dateien entsprechen Version ","files match version ","文件匹配版本 ")}{v.Version})";
    }

    private bool VerifiedInstalled(ModRow row, RadarVariant v)
    {
        // This is a feature availability check, not an activation or conflict
        // check. An in-game toggle and load-order status do not change which
        // functionality the physically installed and verified files contain.
        if (!ValidVariant(v) || row.Removed || !IdentityCompatible(row,v)) return false;
        try
        {
            foreach (var file in v.Files)
            {
                if (ProofFolder(file) is { } folder &&
                    (!row.Folders.Contains(folder, IgnoreCase) || !row.Parts.Any(p => ClaimsFile(p,file.Path)))) return false;
                // Shared menu XML is checked by exact path and digest, not by
                // inferred ownership; the own mod folder proves the association.
                if (!SameProof(HashFile(SafePath(locations.Game,file.Path)),file.Sha256)) return false;
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException)
        {
            return false; // missing, inaccessible, malformed or linked evidence
        }
    }

    private static bool VerifiedArchive(Receipt receipt, RadarVariant v)
    {
        // Archive content is compared without assuming a feature is active.
        if (!ValidVariant(v) ||
            !string.Equals(receipt.Nexus,RadarSource(v.NexusId),StringComparison.Ordinal) ||
            !string.Equals(receipt.Version,v.Version,StringComparison.Ordinal)) return false;
        return v.Files.All(f => receipt.Files.Count(p => IgnoreCase.Equals(p.Path,f.Path) &&
            SameProof(p.Hash,f.Sha256)) == 1);
    }

    internal RadarOverlap[] RadarCompare(ModRow[] rows, Receipt? incoming = null, RadarRule[]? rules = null)
    {
        var results = new List<RadarOverlap>();
        // Keep evidence scoped to this comparison; never reuse stale results across scans.
        var installedProofs = new Dictionary<(ModRow, RadarVariant), bool>();
        bool HasProof(ModRow row, RadarVariant variant)
        {
            var key = (row, variant);
            if (!installedProofs.TryGetValue(key, out var verified))
                installedProofs[key] = verified = VerifiedInstalled(row, variant);
            return verified;
        }
        foreach (var rule in rules ?? VerifiedRadarRules)
        {
            if (rule.Left.NexusId == rule.Right.NexusId) continue;
            var left = rows.Where(r => HasProof(r,rule.Left)).Take(2).ToArray();
            var right = rows.Where(r => HasProof(r,rule.Right)).Take(2).ToArray();
            string? first = null, second = null, installed = null;
            if (incoming is null)
            {
                if (left.Length == 1 && right.Length == 1 && left[0] != right[0])
                { first = Label(left[0],rule.Left); second = Label(right[0],rule.Right); }
            }
            else if (VerifiedArchive(incoming,rule.Left) && right.Length == 1 && left.Length == 0)
            { first = $"{rule.Left.Name ?? NexusArchiveSource(incoming.Name).Name} ({rule.Left.Version})"; second = Label(right[0],rule.Right); installed = second; }
            else if (VerifiedArchive(incoming,rule.Right) && left.Length == 1 && right.Length == 0)
            { first = Label(left[0],rule.Left); second = $"{rule.Right.Name ?? NexusArchiveSource(incoming.Name).Name} ({rule.Right.Version})"; installed = first; }
            if (first is not null && second is not null)
                results.Add(new(first,second,
                    L(rule.German,rule.English,rule.Chinese),RadarSource(rule.Left.NexusId),RadarSource(rule.Right.NexusId),
                    L(rule.GermanNote,rule.EnglishNote,rule.ChineseNote),installed));
        }
        return results.Distinct().ToArray();
    }

    private RadarOverlap[]? RadarForImport(Receipt incoming)
    {
        if (RadarRuleCount == 0) return null;
        try
        {
            var (rows, _) = Scan();
            return RadarCompare(rows,incoming);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or System.Xml.XmlException or ArgumentException)
        {
            // Radar is advisory and never blocks installation on missing evidence.
            // Null distinguishes an unavailable check from a successful empty comparison.
            return null;
        }
    }
}
