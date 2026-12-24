// Written by tools/qeb/content/repaint.py; do not edit by hand.
// The two colours in which a menu shows an icon of the mod. The game draws a picture with two colours only (main and detail).
using System.Collections.Generic;
using ConsoleLib.Console;
using XRL;

namespace QudEvolutionBenchmark
{
    [HasCallAfterGameLoaded]
    public static class QebTint
    {
        // colours -> pictures below Textures/QEB, without ".png"
        static readonly Dictionary<string, string> Table = new Dictionary<string, string>
        {
            { "BK", "Arsenal/PrisonPagoda" },
            { "BO", "Arsenal/ScholarCrown Arsenal/skill_arsenal Body/man_still_hide Body/man_still_lake" },
            { "BW", "Body/man_cloud_sinew Body/man_roc_body" },
            { "BY", "Arsenal/MirrorShield Arsenal/SlipArsFlying Cultivation/scr_azure_cloud_2 Cultivation/scr_blood_lotus_2 Cultivation/scr_borrowed_gait Cultivation/scr_broken_blade_2 Cultivation/scr_cloudstep Cultivation/scr_far_ford_2 Cultivation/scr_frostlamp_2 Cultivation/scr_iron_mountain_2 Cultivation/scr_jade_spring_2 Cultivation/scr_lantern_veil Cultivation/scr_mountain_heart Cultivation/scr_myriad_forge_2 Cultivation/scr_nine_springs_2 Cultivation/scr_paper_shadow_2 Cultivation/scr_patient_ice Cultivation/scr_quiet_wheel Cultivation/scr_small_thunders Cultivation/scr_starless_well_2 Cultivation/scr_still_water_2 Cultivation/scr_thunder_drum_2 Cultivation/scr_uncounted_steps Cultivation/scr_waiting_storm Cultivation/scr_white_crane_2 Martial/fx_ma_barrier Martial/man_azure_cloud_intent_afterimage Martial/man_azure_cloud_piercing_light Martial/man_blood_lotus_dust_afterimage Martial/man_blood_lotus_lotus_bloom Martial/man_broken_blade_empty_scabbard Martial/man_broken_blade_hail_of_shards Martial/man_far_ford_ferry_crossing Martial/man_far_ford_long_way_round Martial/man_free_avalanche_step Martial/man_free_cut_from_the_wall Martial/man_free_empty_vessel Martial/man_free_fold_slip Martial/man_free_gale_sweep Martial/man_free_glass_evasion Martial/man_free_held_beat Martial/man_free_lightning_charge Martial/man_free_long_fast Martial/man_free_mind_shelter Martial/man_free_reed_counter Martial/man_free_short_fold Martial/man_free_stair_sweep Martial/man_free_three_lights_orbit Martial/man_free_withering_blight Martial/man_frostlamp_breath_on_glass Martial/man_frostlamp_lamp_of_winter Martial/man_iron_mountain_iron_barrier Martial/man_iron_mountain_mountain_leap Martial/man_jade_spring_mist_leap Martial/man_jade_spring_vitality_barrier Martial/man_myriad_forge_bellows_charge Martial/man_myriad_forge_plate_barrier Martial/man_nine_springs_doppelganger Martial/man_nine_springs_soul_needle Martial/man_paper_shadow_screen_of_silk Martial/man_paper_shadow_trapdoor Martial/man_starless_well_name_let_go Martial/man_starless_well_well_opens Martial/man_still_water_mirror_pool Martial/man_still_water_tide_fold Martial/man_thunder_drum_flash_shade Martial/man_thunder_drum_rolling_thunder Martial/man_white_crane_crane_flight Martial/man_white_crane_evening_bell Martial/tech_azure_cloud_intent_afterimage Martial/tech_azure_cloud_piercing_light Martial/tech_broken_blade_empty_scabbard Martial/tech_broken_blade_hail_of_shards Martial/tech_far_ford_ferry_crossing Martial/tech_free_avalanche_step Martial/tech_free_cold_cloak Martial/tech_free_empty_vessel Martial/tech_free_fold_slip Martial/tech_free_gale_sweep Martial/tech_free_glass_evasion Martial/tech_free_lightning_charge Martial/tech_free_reed_counter Martial/tech_free_short_fold Martial/tech_free_stair_sweep Martial/tech_frostlamp_breath_on_glass Martial/tech_frostlamp_lamp_of_winter Martial/tech_iron_mountain_iron_barrier Martial/tech_jade_spring_mist_leap Martial/tech_myriad_forge_bellows_charge Martial/tech_myriad_forge_plate_barrier Martial/tech_nine_springs_doppelganger Martial/tech_starless_well_name_let_go Martial/tech_starless_well_nothing_to_lose Martial/tech_starless_well_well_opens Martial/tech_still_water_mirror_pool Martial/tech_still_water_tide_fold Martial/tech_thunder_drum_flash_shade Martial/tech_white_crane_crane_flight Martial/tech_white_crane_evening_bell Sect/realm_gate" },
            { "CG", "Arsenal/SerpentBracer" },
            { "CR", "Arsenal/NineTurnCauldron Body/art_titan Body/realm_1 Body/realm_6" },
            { "CY", "Arsenal/TalFrostSeal Cultivation/skill_qi Cultivation/spirit_stone" },
            { "Cg", "Martial/cat_E Martial/ma_mastery_2 Martial/tech_free_withering_blight Martial/tech_jade_spring_vitality_barrier" },
            { "Cr", "Arsenal/RiverstoneBracer Body/art_fleet Body/hall Martial/grade_0 Npc/hermit Sect/gate_orthodox Sect/pedestal" },
            { "GY", "Arsenal/SlipArsWorn Arsenal/TalReturningSpring Martial/fx_ma_mend" },
            { "Gy", "Body/fx_bath" },
            { "KM", "Arsenal/ShadeFlyer" },
            { "KY", "Arsenal/TalPaperDouble" },
            { "MK", "Arsenal/NightCloak Cultivation/mastery_4 Sect/gate_demonic" },
            { "MW", "Arsenal/TalSoulSever" },
            { "Mg", "Npc/rogue_adept" },
            { "OK", "Martial/cat_V" },
            { "OW", "Arsenal/TalHeavenFall" },
            { "OY", "Arsenal/DawnCrown Arsenal/SlipArsGuards Body/fx_breakthrough Cultivation/fx_breakthrough Cultivation/scr_azure_cloud_3 Cultivation/scr_blood_lotus_3 Cultivation/scr_boundless_sea Cultivation/scr_broken_blade_3 Cultivation/scr_empty_seat Cultivation/scr_far_ford_3 Cultivation/scr_first_sky Cultivation/scr_frostlamp_3 Cultivation/scr_green_seed Cultivation/scr_heaven_without_name Cultivation/scr_iron_mountain_3 Cultivation/scr_jade_spring_3 Cultivation/scr_myriad_forge_3 Cultivation/scr_nine_springs_3 Cultivation/scr_one_lamp_one_lake Cultivation/scr_paper_shadow_3 Cultivation/scr_starless_well_3 Cultivation/scr_starmetal Cultivation/scr_still_water_3 Cultivation/scr_thunder_drum_3 Cultivation/scr_unlit_stage Cultivation/scr_unspoken_decree Cultivation/scr_well_without_wall Cultivation/scr_white_crane_3 Martial/grade_3 Martial/man_azure_cloud_heaven_fold_stride Martial/man_azure_cloud_sword_formation Martial/man_blood_lotus_lotus_barrier Martial/man_blood_lotus_river_charge Martial/man_broken_blade_over_the_wall Martial/man_broken_blade_wall_of_hilts Martial/man_far_ford_parcel_returned Martial/man_far_ford_shore_meets_shore Martial/man_free_between_scenes Martial/man_free_cloudless_bolt Martial/man_free_fold_bulwark Martial/man_free_folded_crossing Martial/man_free_four_symbols_orbit Martial/man_free_hollow_deflection Martial/man_free_last_forgetting Martial/man_free_ray_dash Martial/man_free_spirit_double Martial/man_free_star_bulwark Martial/man_free_star_drop Martial/man_free_tribulation_descent Martial/man_free_void_tide Martial/man_free_winter_stayed Martial/man_frostlamp_frozen_lake_wall Martial/man_frostlamp_glacier_road Martial/man_iron_mountain_pillar_collapse Martial/man_iron_mountain_pillar_deflection Martial/man_jade_spring_herb_blossom Martial/man_jade_spring_leaf_shade Martial/man_myriad_forge_anvil_deflection Martial/man_myriad_forge_star_smelting Martial/man_nine_springs_lantern_veil Martial/man_nine_springs_springs_crossing Martial/man_paper_shadow_final_curtain Martial/man_paper_shadow_understudy Martial/man_starless_well_depth_answers Martial/man_starless_well_through_the_bottom Martial/man_still_water_moon_afterimage Martial/man_still_water_star_river_lance Martial/man_thunder_drum_stormfront_charge Martial/man_thunder_drum_tribulation_answer Martial/man_white_crane_dawn_procession Martial/man_white_crane_feather_double Martial/tech_broken_blade_over_the_wall Martial/tech_free_cloudless_bolt Martial/tech_free_ray_dash Martial/tech_free_star_drop Martial/tech_free_thunder_deflection Martial/tech_free_thunder_thread Martial/tech_free_tribulation_descent Martial/tech_free_winter_stayed Martial/tech_frostlamp_glacier_road Martial/tech_iron_mountain_pillar_collapse Martial/tech_jade_spring_herb_blossom Martial/tech_jade_spring_leaf_shade Martial/tech_myriad_forge_anvil_deflection Martial/tech_myriad_forge_star_smelting Martial/tech_still_water_moon_afterimage Martial/tech_still_water_star_river_lance Martial/tech_thunder_drum_second_stroke Martial/tech_thunder_drum_stormfront_charge Martial/tech_thunder_drum_tribulation_answer Martial/tech_white_crane_dawn_procession Martial/tech_white_crane_feather_double" },
            { "Ob", "Arsenal/MountainSash Arsenal/SmithHammer Body/man_sun_furnace Body/man_thousand_faces Martial/ma_slot_empty Npc/artisan Npc/seeker" },
            { "RC", "Arsenal/SunderingDao" },
            { "RK", "Arsenal/CinderCrow" },
            { "RW", "Arsenal/PhoenixBoots Arsenal/TalFireSpark" },
            { "RY", "Arsenal/SlipArsTalismans Body/art_furnace Body/man_forge_body Martial/fx_ma_mark Martial/fx_ma_wound Martial/skill_martial Martial/tech_blood_lotus_lotus_pursuit Martial/tech_blood_lotus_river_charge" },
            { "Rw", "Arsenal/PaperUmbrella" },
            { "Ry", "Arsenal/PhoenixRobe Arsenal/RedTasselSpear Body/man_stone_lifting Martial/tech_azure_cloud_cloudstep_dash Martial/tech_azure_cloud_heaven_fold_stride Martial/tech_azure_cloud_mirror_posture Martial/tech_azure_cloud_sword_formation Martial/tech_blood_lotus_guarding_bud Martial/tech_blood_lotus_lotus_barrier Martial/tech_blood_lotus_lotus_bloom Martial/tech_blood_lotus_petal_cut Martial/tech_broken_blade_notch_parry Martial/tech_broken_blade_short_reach_rush Martial/tech_broken_blade_wall_of_hilts Martial/tech_far_ford_parcel_returned Martial/tech_far_ford_shore_meets_shore Martial/tech_free_between_scenes Martial/tech_free_ember_finger Martial/tech_free_fold_bulwark Martial/tech_free_folded_crossing Martial/tech_free_hollow_deflection Martial/tech_free_last_forgetting Martial/tech_free_marsh_skip Martial/tech_free_reaver_charge Martial/tech_free_rockfall_burst Martial/tech_free_smoke_sidestep Martial/tech_free_spirit_double Martial/tech_free_star_bulwark Martial/tech_free_twin_moon_orbit Martial/tech_free_void_tide Martial/tech_free_wellspring_breath Martial/tech_frostlamp_frozen_lake_wall Martial/tech_frostlamp_icicle_finger Martial/tech_frostlamp_skate_step Martial/tech_iron_mountain_boulder_charge Martial/tech_iron_mountain_granite_stance Martial/tech_iron_mountain_mountain_palm Martial/tech_iron_mountain_settled_slip Martial/tech_jade_spring_thorn_palm Martial/tech_myriad_forge_ember_dash Martial/tech_myriad_forge_ember_shot Martial/tech_myriad_forge_furnace_ward Martial/tech_myriad_forge_spark_evasion Martial/tech_nine_springs_springs_crossing Martial/tech_paper_shadow_final_curtain Martial/tech_paper_shadow_understudy Martial/tech_starless_well_depth_answers Martial/tech_starless_well_gap_in_the_world Martial/tech_starless_well_through_the_bottom Martial/tech_still_water_redirect_stance Martial/tech_still_water_ripple_step Martial/tech_still_water_water_palm Martial/tech_white_crane_lantern_beam" },
            { "WK", "Cultivation/mastery_3 Cultivation/talent_earth" },
            { "WO", "Arsenal/TalGoldenLight" },
            { "WY", "Arsenal/SlipArsHeaven Arsenal/StarfallJian Cultivation/fx_absorb Cultivation/realm_babe Cultivation/realm_base Cultivation/realm_core Cultivation/realm_dot Cultivation/realm_flame Cultivation/realm_sun Cultivation/realm_thread" },
            { "Wb", "Arsenal/KiteSpear Arsenal/KunlunShield Arsenal/ThunderheadDao Body/man_ninefold_wyrm Body/man_thousand_li_soles Body/man_unfilled_vessel Body/man_white_bone_lantern" },
            { "Wm", "Arsenal/DragonspineSpear Body/man_deathless_toad Body/man_drumskin Body/man_ninth_stroke Body/skill_body" },
            { "Wr", "Arsenal/BronzeBell Body/man_vajra_mountain Body/realm_5 Cultivation/talent_heaven Martial/fx_ma_stance Martial/ma_slot_full" },
            { "Ww", "Martial/ma_mastery_3" },
            { "YB", "Arsenal/SilkGloves Arsenal/TalThunderCall" },
            { "YK", "Arsenal/CloudBoots Arsenal/CloudsplitJian Arsenal/CraneCloak Arsenal/IronrootSpear Arsenal/SaltwindDao Arsenal/TwinFishBlades Body/realm_2 Body/realm_4 Cultivation/mastery_1 Cultivation/mastery_2 Martial/ma_mastery_1 Sect/RelicLamp" },
            { "YO", "Npc/ancient" },
            { "YR", "Arsenal/FoxMask Npc/ascetic" },
            { "Yb", "Arsenal/NineRingFlyer Body/man_lamp_oil Cultivation/talent_sky Martial/cat_D Martial/fx_ma_afterimage Martial/grade_2" },
            { "Yc", "Arsenal/MistRobe" },
            { "Yg", "Arsenal/MirefangDao Body/realm_3" },
            { "Ym", "Martial/fx_ma_ward Martial/ma_mastery_4 Martial/tech_blood_lotus_crimson_slip Martial/tech_blood_lotus_dust_afterimage Martial/tech_far_ford_caravan_trot Martial/tech_far_ford_customs_evasion Martial/tech_far_ford_ferry_pole Martial/tech_far_ford_long_way_round Martial/tech_far_ford_packed_cart Martial/tech_free_cut_from_the_wall Martial/tech_free_dusk_afterimage Martial/tech_free_held_beat Martial/tech_free_lone_star_orbit Martial/tech_free_long_fast Martial/tech_free_mind_shelter Martial/tech_free_three_lights_orbit Martial/tech_iron_mountain_mountain_leap Martial/tech_nine_springs_ghost_step Martial/tech_nine_springs_lantern_veil Martial/tech_nine_springs_shadow_step Martial/tech_nine_springs_soul_needle Martial/tech_nine_springs_spirit_ward Martial/tech_nine_springs_whisper_strike Martial/tech_paper_shadow_black_clothed_step Martial/tech_paper_shadow_needle_in_sleeve Martial/tech_paper_shadow_painted_mask Martial/tech_paper_shadow_screen_of_silk Martial/tech_paper_shadow_stage_left Martial/tech_paper_shadow_trapdoor Martial/tech_thunder_drum_grounded_ward Martial/tech_thunder_drum_rolling_thunder Sect/RelicMask" },
            { "Yo", "Martial/tech_free_four_symbols_orbit Martial/tech_iron_mountain_pillar_deflection" },
            { "Yr", "Arsenal/ArtisanCompass Arsenal/AshwoodSpear Arsenal/BaguaMirror Arsenal/BloodpetalDao Arsenal/CottonRobe Arsenal/OxtailDao Body/realm_0 Martial/fx_ma_deflect Npc/talisman Sect/RelicDrum Sect/realm_return" },
            { "Yw", "Arsenal/FrostfernJian Martial/tech_azure_cloud_cloud_evasion Martial/tech_azure_cloud_cloud_sword_qi Martial/tech_broken_blade_deserters_slip Martial/tech_broken_blade_snapped_edge Martial/tech_free_bell_toll Martial/tech_free_frog_leap Martial/tech_free_frost_palm Martial/tech_free_hearth_guard Martial/tech_free_lantern_shield Martial/tech_free_reed_slip Martial/tech_free_roadrunner_dash Martial/tech_frostlamp_hush_of_snow Martial/tech_frostlamp_snow_mantle Martial/tech_jade_spring_spring_evasion Martial/tech_starless_well_falling_inward Martial/tech_still_water_ripple_evasion Martial/tech_thunder_drum_between_strokes Martial/tech_thunder_drum_drumroll_dash Martial/tech_white_crane_crane_sidestep Martial/tech_white_crane_monk_stride Martial/tech_white_crane_paper_shield" },
            { "bO", "Arsenal/ChaosBell Arsenal/CloudSash Arsenal/ConstellationRobe Arsenal/EmberveinJian Arsenal/EmptyMindJian Arsenal/SoulLamp Sect/cache" },
            { "bW", "Arsenal/HorizonSpear Arsenal/SeveredSkyFlyer Arsenal/XuanwuArmour Body/man_salt_cured" },
            { "bY", "Arsenal/GlacierSpear Arsenal/MoonwellJian Body/man_river_bather Sect/RelicAzure" },
            { "bo", "Arsenal/CrimsonTideDao Body/art_undying Martial/cat_O" },
            { "bw", "Arsenal/ShadowBoots Body/art_bulwark Body/man_hollow_bone Body/man_lacquer_skin Cultivation/study Cultivation/talent_mortal Sect/RelicLantern Sect/RelicPebble" },
            { "by", "Arsenal/RiverJian Body/man_thunder_marrow Cultivation/skill_cultivation Sect/RelicStar" },
            { "cY", "Arsenal/SlipArsBlades Arsenal/TalWindStep Body/man_caravan" },
            { "cg", "Body/bath1 Body/bath2 Body/bath3 Body/bath4" },
            { "gW", "Arsenal/TalThornVine" },
            { "gY", "Arsenal/JadeMortar Arsenal/ReedSpear Arsenal/SlipArsSpears Arsenal/WillowJian Body/man_herb_marrow Body/man_white_ape Cultivation/pendant Cultivation/scr_azure_cloud_1 Cultivation/scr_blood_lotus_1 Cultivation/scr_broken_blade_1 Cultivation/scr_far_ford_1 Cultivation/scr_frostlamp_1 Cultivation/scr_iron_mountain_1 Cultivation/scr_jade_spring_1 Cultivation/scr_lantern_bearer Cultivation/scr_myriad_forge_1 Cultivation/scr_nine_springs_1 Cultivation/scr_paper_shadow_1 Cultivation/scr_red_dust Cultivation/scr_sleeping_ember Cultivation/scr_smith_quench Cultivation/scr_starless_well_1 Cultivation/scr_still_water_1 Cultivation/scr_thunder_drum_1 Cultivation/scr_wayfarer Cultivation/scr_white_crane_1 Martial/man_azure_cloud_cloudstep_dash Martial/man_azure_cloud_mirror_posture Martial/man_blood_lotus_crimson_slip Martial/man_blood_lotus_petal_cut Martial/man_broken_blade_notch_parry Martial/man_broken_blade_short_reach_rush Martial/man_far_ford_customs_evasion Martial/man_far_ford_ferry_pole Martial/man_free_bell_toll Martial/man_free_dusk_afterimage Martial/man_free_lantern_shield Martial/man_free_marsh_skip Martial/man_free_reaver_charge Martial/man_free_rockfall_burst Martial/man_free_thunder_deflection Martial/man_free_thunder_thread Martial/man_free_twin_moon_orbit Martial/man_free_wellspring_breath Martial/man_frostlamp_skate_step Martial/man_frostlamp_snow_mantle Martial/man_iron_mountain_boulder_charge Martial/man_iron_mountain_granite_stance Martial/man_jade_spring_spring_evasion Martial/man_jade_spring_thorn_palm Martial/man_myriad_forge_ember_shot Martial/man_myriad_forge_spark_evasion Martial/man_nine_springs_ghost_step Martial/man_nine_springs_spirit_ward Martial/man_paper_shadow_black_clothed_step Martial/man_paper_shadow_painted_mask Martial/man_starless_well_forgotten_step Martial/man_starless_well_gap_in_the_world Martial/man_still_water_redirect_stance Martial/man_still_water_ripple_step Martial/man_thunder_drum_between_strokes Martial/man_thunder_drum_second_stroke Martial/man_white_crane_crane_sidestep Martial/man_white_crane_lantern_beam" },
            { "gw", "Martial/grade_1" },
            { "gy", "Martial/tech_jade_spring_mending_breath Martial/tech_jade_spring_willow_step Martial/tech_starless_well_forgotten_step" },
            { "mW", "Arsenal/AzureDragonFlyer Body/man_cold_bone" },
            { "mY", "Arsenal/TalEarthEscape" },
            { "oK", "Arsenal/LamellarArmour Cultivation/mastery_0 Cultivation/scr_unknown Martial/ma_mastery_0 Npc/martialist Npc/rogue_blade Npc/rogue_lord Sect/gate_independent" },
            { "oY", "Body/pill1 Body/pill2 Body/pill3 Body/pill4" },
            { "ob", "Npc/alchemist" },
            { "rC", "Arsenal/SwallowNeedle Body/man_blood_furnace" },
            { "rW", "Arsenal/StrawSandals" },
            { "rY", "Arsenal/LotusShield Arsenal/TigerboneDao Body/blood1 Body/blood2 Body/blood3 Body/blood4 Body/man_jade_bone Body/man_quarryman" },
            { "ry", "Body/man_copper_hide Body/man_mended_steel Body/man_tiger_crouch Martial/ma_study" },
            { "wK", "Npc/wanderer" },
            { "wY", "Cultivation/scr_azure_cloud_0 Cultivation/scr_blood_lotus_0 Cultivation/scr_broken_blade_0 Cultivation/scr_emberheart Cultivation/scr_far_ford_0 Cultivation/scr_frostlamp_0 Cultivation/scr_hearthstone Cultivation/scr_iron_mountain_0 Cultivation/scr_jade_spring_0 Cultivation/scr_myriad_forge_0 Cultivation/scr_nine_springs_0 Cultivation/scr_paper_shadow_0 Cultivation/scr_roadside Cultivation/scr_saltmarsh Cultivation/scr_starless_well_0 Cultivation/scr_still_water_0 Cultivation/scr_thunder_drum_0 Cultivation/scr_white_crane_0 Martial/man_azure_cloud_cloud_evasion Martial/man_azure_cloud_cloud_sword_qi Martial/man_blood_lotus_guarding_bud Martial/man_blood_lotus_lotus_pursuit Martial/man_broken_blade_deserters_slip Martial/man_broken_blade_snapped_edge Martial/man_far_ford_caravan_trot Martial/man_far_ford_packed_cart Martial/man_free_cold_cloak Martial/man_free_ember_finger Martial/man_free_frog_leap Martial/man_free_frost_palm Martial/man_free_hearth_guard Martial/man_free_lone_star_orbit Martial/man_free_reed_slip Martial/man_free_roadrunner_dash Martial/man_free_smoke_sidestep Martial/man_frostlamp_hush_of_snow Martial/man_frostlamp_icicle_finger Martial/man_iron_mountain_mountain_palm Martial/man_iron_mountain_settled_slip Martial/man_jade_spring_mending_breath Martial/man_jade_spring_willow_step Martial/man_myriad_forge_ember_dash Martial/man_myriad_forge_furnace_ward Martial/man_nine_springs_shadow_step Martial/man_nine_springs_whisper_strike Martial/man_paper_shadow_needle_in_sleeve Martial/man_paper_shadow_stage_left Martial/man_starless_well_falling_inward Martial/man_starless_well_nothing_to_lose Martial/man_still_water_ripple_evasion Martial/man_still_water_water_palm Martial/man_thunder_drum_drumroll_dash Martial/man_thunder_drum_grounded_ward Martial/man_white_crane_monk_stride Martial/man_white_crane_paper_shield Sect/RelicSeed" },
            { "wb", "Arsenal/RhinoArmour Npc/swordhermit" },
            { "wy", "Body/fx_train" },
            { "yB", "Cultivation/cv_outer_starless_well Npc/starless_well_core Npc/starless_well_envoy Npc/starless_well_outer Npc/starless_well_specialist Sect/starless_well_banner Sect/starless_well_disciple Sect/starless_well_elder Sect/starless_well_master Sect/starless_well_steward Sect/starless_well_token Sect/starless_well_warden" },
            { "yC", "Cultivation/cv_outer_frostlamp Npc/frostlamp_core Npc/frostlamp_envoy Npc/frostlamp_outer Npc/frostlamp_specialist Sect/frostlamp_banner Sect/frostlamp_disciple Sect/frostlamp_elder Sect/frostlamp_master Sect/frostlamp_steward Sect/frostlamp_token Sect/frostlamp_warden" },
            { "yG", "Cultivation/cv_outer_far_ford Npc/far_ford_core Npc/far_ford_envoy Npc/far_ford_outer Npc/far_ford_specialist Sect/far_ford_banner Sect/far_ford_disciple Sect/far_ford_elder Sect/far_ford_master Sect/far_ford_steward Sect/far_ford_token Sect/far_ford_warden" },
            { "yK", "Npc/healer Sect/pillar Sect/stele" },
            { "yM", "Cultivation/cv_outer_paper_shadow Npc/paper_shadow_core Npc/paper_shadow_envoy Npc/paper_shadow_outer Npc/paper_shadow_specialist Sect/paper_shadow_banner Sect/paper_shadow_disciple Sect/paper_shadow_elder Sect/paper_shadow_master Sect/paper_shadow_steward Sect/paper_shadow_token Sect/paper_shadow_warden" },
            { "yO", "Cultivation/cv_outer_myriad_forge Npc/myriad_forge_core Npc/myriad_forge_envoy Npc/myriad_forge_outer Npc/myriad_forge_specialist Sect/myriad_forge_banner Sect/myriad_forge_disciple Sect/myriad_forge_elder Sect/myriad_forge_master Sect/myriad_forge_steward Sect/myriad_forge_token Sect/myriad_forge_warden" },
            { "yR", "Arsenal/TalIronGuard Arsenal/WindBanner Cultivation/cv_outer_broken_blade Npc/broken_blade_core Npc/broken_blade_envoy Npc/broken_blade_outer Npc/broken_blade_specialist Sect/broken_blade_banner Sect/broken_blade_disciple Sect/broken_blade_elder Sect/broken_blade_master Sect/broken_blade_steward Sect/broken_blade_token Sect/broken_blade_warden" },
            { "yW", "Cultivation/cv_outer_thunder_drum Npc/thunder_drum_core Npc/thunder_drum_envoy Npc/thunder_drum_outer Npc/thunder_drum_specialist Sect/thunder_drum_banner Sect/thunder_drum_disciple Sect/thunder_drum_elder Sect/thunder_drum_master Sect/thunder_drum_steward Sect/thunder_drum_token Sect/thunder_drum_warden" },
            { "yY", "Cultivation/cv_outer_white_crane Npc/white_crane_core Npc/white_crane_envoy Npc/white_crane_outer Npc/white_crane_specialist Sect/white_crane_banner Sect/white_crane_disciple Sect/white_crane_elder Sect/white_crane_master Sect/white_crane_steward Sect/white_crane_token Sect/white_crane_warden" },
            { "yb", "Cultivation/cv_outer_azure_cloud Npc/azure_cloud_core Npc/azure_cloud_envoy Npc/azure_cloud_outer Npc/azure_cloud_specialist Sect/azure_cloud_banner Sect/azure_cloud_disciple Sect/azure_cloud_elder Sect/azure_cloud_master Sect/azure_cloud_steward Sect/azure_cloud_token Sect/azure_cloud_warden" },
            { "yc", "Cultivation/cv_outer_still_water Npc/still_water_core Npc/still_water_envoy Npc/still_water_outer Npc/still_water_specialist Sect/still_water_banner Sect/still_water_disciple Sect/still_water_elder Sect/still_water_master Sect/still_water_steward Sect/still_water_token Sect/still_water_warden" },
            { "yg", "Cultivation/cv_outer_jade_spring Npc/jade_spring_core Npc/jade_spring_envoy Npc/jade_spring_outer Npc/jade_spring_specialist Sect/jade_spring_banner Sect/jade_spring_disciple Sect/jade_spring_elder Sect/jade_spring_master Sect/jade_spring_steward Sect/jade_spring_token Sect/jade_spring_warden" },
            { "ym", "Cultivation/cv_outer_nine_springs Npc/nine_springs_core Npc/nine_springs_envoy Npc/nine_springs_outer Npc/nine_springs_specialist Sect/nine_springs_banner Sect/nine_springs_disciple Sect/nine_springs_elder Sect/nine_springs_master Sect/nine_springs_steward Sect/nine_springs_token Sect/nine_springs_warden" },
            { "yr", "Arsenal/HideArmour Arsenal/PeachwoodFlyer Arsenal/TortoiseShield Cultivation/cv_heir Cultivation/cv_outer_blood_lotus Cultivation/cv_wanderer Npc/apprentice Npc/blood_lotus_core Npc/blood_lotus_envoy Npc/blood_lotus_outer Npc/blood_lotus_specialist Sect/blood_lotus_banner Sect/blood_lotus_disciple Sect/blood_lotus_elder Sect/blood_lotus_master Sect/blood_lotus_steward Sect/blood_lotus_token Sect/blood_lotus_warden Sect/board" },
            { "yw", "Cultivation/cv_outer_iron_mountain Npc/iron_mountain_core Npc/iron_mountain_envoy Npc/iron_mountain_outer Npc/iron_mountain_specialist Sect/iron_mountain_banner Sect/iron_mountain_disciple Sect/iron_mountain_elder Sect/iron_mountain_master Sect/iron_mountain_steward Sect/iron_mountain_token Sect/iron_mountain_warden" },
        };
        static Dictionary<string, string> of;

        static string Pair(string tile)
        {
            if (of == null)
            {
                var d = new Dictionary<string, string>();
                foreach (var row in Table) foreach (var n in row.Value.Split(' ')) d["QEB/" + n + ".png"] = row.Key;
                of = d;
            }
            string p; return tile != null && of.TryGetValue(tile, out p) ? p : "yW";
        }

        public static Renderable Icon(string tile) { string p = Pair(tile); return new Renderable(tile, " ", "&" + p[0], null, p[1]); }

        public static Renderable Ability(string tile) { string p = Pair(tile); return Renderable.UITile(tile, p[0], p[1]); }

        /// <summary>v1.0.0: the second ability of the eleven original species has its own picture; a save from before keeps the picture of the first. The new tile, or null = nothing to change.</summary>
        internal static string Second(string command, string tile)
        {
            const string a = "qeb.cmd.", b = ".secondary", dir = "QEB/Abilities/"; if (command == null || !command.StartsWith(a) || !command.EndsWith(b) || command.Length <= a.Length + b.Length) return null;
            string s = command.Substring(a.Length, command.Length - a.Length - b.Length); return tile == dir + s + "_core_icon.png" ? dir + s + "_secondary_icon.png" : null;
        }

        /// <summary>v1.0.0: four abilities that had a letter instead of a picture. Null = not one of them.</summary>
        internal static string Bare(string command, string name)
        {
            const string dir = "QEB/Abilities/";
            if (command == QebThermal.Command) return dir + (name != null && name.StartsWith("Still") ? "still_cold_icon.png" : "contain_heat_icon.png");
            return command == "qeb.cmd.earth.burrow" ? dir + "earth_burrow_icon.png" : command == "QebReachCut" ? dir + "reach_cut_icon.png" : null;
        }

        /// <summary>A new picture. Once drawn, the game keeps copies of the old one for the other states.</summary>
        internal static void Give(XRL.World.Parts.ActivatedAbilityEntry e, string tile) { e.UITileDefault = Ability(tile); e.UITileToggleOn = e.UITileCoolingDown = e.UITileDisabled = null; }

        /// <summary>The ability bar of an older save: a saved icon of ours in the old grey and gold takes its two colours. Nothing else of the ability is touched.</summary>
        [CallAfterGameLoaded]
        public static void AfterLoad()
        {
            var all = The.Player == null || The.Player.ActivatedAbilities == null ? null : The.Player.ActivatedAbilities.AbilityByGuid; if (all == null) return;
            foreach (var e in all.Values)
            {
                var t = e == null ? null : e.UITileDefault; string own = e == null ? null : t == null || string.IsNullOrEmpty(t.Tile) ? Bare(e.Command, e.DisplayName) : Second(e.Command, t.Tile);
                if (own != null) { Give(e, own); continue; }
                if (t == null || t.Tile == null || t.DetailColor != 'W' || t.TileColor != "&y" || Pair(t.Tile) == "yW") continue;
                e.UITileDefault = Ability(t.Tile);
            }
        }
    }
}
