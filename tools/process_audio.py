"""Reprocess / re-download the CC0 sound sources used in Game/Assets/Oploo/Audio.

Usage (from repo root):
    python tools/process_audio.py                 # process already-downloaded sources in --src
    python tools/process_audio.py --fetch         # first download missing sources (freesound HQ preview mp3 + kenney zips)
    python tools/process_audio.py --src D:/some/dir --out Game/Assets/Oploo/Audio

Source layout expected under <src>:
    fs/<id>_*.mp3     freesound public HQ previews (CC0 sounds, names in FREESOUND below)
    kenney/<pack>/... extracted Kenney.nl pack zips (CC0), e.g. kenney/impact-sounds/Audio/footstep_grass_000.ogg

All outputs: mono, 44.1 kHz, PCM16 WAV, metadata stripped, DC removed, silence trimmed, short fades, peak-normalised.
See CREDITS.md for the per-file provenance table.
"""
import argparse, glob, json, os, subprocess, sys, wave
import numpy as np

FREESOUND = {
 "118964": {
  "page": "https://freesound.org/people/esperri/sounds/118964/",
  "hq": "https://cdn.freesound.org/previews/118/118964_1990695-hq.mp3",
  "file": "118964_Freesound_Dog_Bark_4_wav_by_esperri.mp3",
  "title": "Dog Bark 4.wav"
 },
 "122103": {
  "page": "https://freesound.org/people/greatmganga/sounds/122103/",
  "hq": "https://cdn.freesound.org/previews/122/122103_1204841-hq.mp3",
  "file": "122103_Freesound_dshk_01_wav_by_greatmganga.mp3",
  "title": "dshk_01.wav"
 },
 "135034": {
  "page": "https://freesound.org/people/MrLindstrom/sounds/135034/",
  "hq": "https://cdn.freesound.org/previews/135/135034_2466312-hq.mp3",
  "file": "135034_Freesound_Windloop6sec_wav_by_MrLindstro.mp3",
  "title": "Windloop6sec.wav"
 },
 "138480": {
  "page": "https://freesound.org/people/JustInvoke/sounds/138480/",
  "hq": "https://cdn.freesound.org/previews/138/138480_758593-hq.mp3",
  "file": "138480_Freesound_Bullet_Blood_3_by_JustInvoke.mp3",
  "title": "Bullet Blood 3"
 },
 "163460": {
  "page": "https://freesound.org/people/LeMudCrab/sounds/163460/",
  "hq": "https://cdn.freesound.org/previews/163/163460_2263027-hq.mp3",
  "file": "163460_Freesound_Sniper_Shot_by_LeMudCrab.mp3",
  "title": "Sniper Shot"
 },
 "180977": {
  "page": "https://freesound.org/people/SuperStudioBR/sounds/180977/",
  "hq": "https://cdn.freesound.org/previews/180/180977_3370987-hq.mp3",
  "file": "180977_Freesound_Barking_Dog_by_SuperStudioBR.mp3",
  "title": "Barking Dog"
 },
 "204204": {
  "page": "https://freesound.org/people/Danwardvs/sounds/204204/",
  "hq": "https://cdn.freesound.org/previews/204/204204_3310361-hq.mp3",
  "file": "204204_Freesound_22_Bolt_wav_by_Danwardvs.mp3",
  "title": "22 Bolt.wav"
 },
 "204610": {
  "page": "https://freesound.org/people/pikachu09/sounds/204610/",
  "hq": "https://cdn.freesound.org/previews/204/204610_3439254-hq.mp3",
  "file": "204610_Freesound_Monster_snarl_3_wav_by_pikachu.mp3",
  "title": "Monster snarl 3.wav"
 },
 "204611": {
  "page": "https://freesound.org/people/pikachu09/sounds/204611/",
  "hq": "https://cdn.freesound.org/previews/204/204611_3439254-hq.mp3",
  "file": "204611_Freesound_Monster_Snarl_4_by_pikachu09.mp3",
  "title": "Monster Snarl 4"
 },
 "212607": {
  "page": "https://freesound.org/people/pgi/sounds/212607/",
  "hq": "https://cdn.freesound.org/previews/212/212607_1654571-hq.mp3",
  "file": "212607_Freesound_Machine_Gun_002_single_shot_og.mp3",
  "title": "Machine Gun 002 - single shot.ogg"
 },
 "258198": {
  "page": "https://freesound.org/people/wadaltmon/sounds/258198/",
  "hq": "https://cdn.freesound.org/previews/258/258198_4675419-hq.mp3",
  "file": "258198_Freesound_Thompson_SMG_Shot_by_wadaltmon.mp3",
  "title": "Thompson SMG Shot"
 },
 "272380": {
  "page": "https://freesound.org/people/danhelbling/sounds/272380/",
  "hq": "https://cdn.freesound.org/previews/272/272380_4783367-hq.mp3",
  "file": "272380_Freesound_Footsteps_On_Sidewalk_wav_by_d.mp3",
  "title": "Footsteps On Sidewalk.wav"
 },
 "277058": {
  "page": "https://freesound.org/people/kwahmah_02/sounds/277058/",
  "hq": "https://cdn.freesound.org/previews/277/277058_4486188-hq.mp3",
  "file": "277058_Freesound_Single_Dog_Bark_by_kwahmah_02.mp3",
  "title": "Single Dog Bark"
 },
 "346625": {
  "page": "https://freesound.org/people/bigmonmulgrew/sounds/346625/",
  "hq": "https://cdn.freesound.org/previews/346/346625_6260145-hq.mp3",
  "file": "346625_Freesound_zombie_grunt_mp3_by_bigmonmulg.mp3",
  "title": "zombie_grunt.mp3"
 },
 "346626": {
  "page": "https://freesound.org/people/bigmonmulgrew/sounds/346626/",
  "hq": "https://cdn.freesound.org/previews/346/346626_6260145-hq.mp3",
  "file": "346626_Freesound_zombie_moan_mp3_by_bigmonmulgr.mp3",
  "title": "zombie_moan.mp3"
 },
 "350750": {
  "page": "https://freesound.org/people/aerror/sounds/350750/",
  "hq": "https://cdn.freesound.org/previews/350/350750_2472895-hq.mp3",
  "file": "350750_Freesound_stonehit1_wav_by_aerror.mp3",
  "title": "stonehit1.wav"
 },
 "361470": {
  "page": "https://freesound.org/people/Jofae/sounds/361470/",
  "hq": "https://cdn.freesound.org/previews/361/361470_6512973-hq.mp3",
  "file": "361470_Freesound_Crow_Caw_by_Jofae.mp3",
  "title": "Crow Caw"
 },
 "371440": {
  "page": "https://freesound.org/people/morganpurkis/sounds/371440/",
  "hq": "https://cdn.freesound.org/previews/371/371440_5937039-hq.mp3",
  "file": "371440_Freesound_Single_Pistol_Gunshot_2_wav_by.mp3",
  "title": "Single Pistol Gunshot 2.wav"
 },
 "379977": {
  "page": "https://freesound.org/people/morganpurkis/sounds/379977/",
  "hq": "https://cdn.freesound.org/previews/379/379977_5937039-hq.mp3",
  "file": "379977_Freesound_Inserting_Magazine_wav_by_morg.mp3",
  "title": "Inserting Magazine.wav"
 },
 "379982": {
  "page": "https://freesound.org/people/morganpurkis/sounds/379982/",
  "hq": "https://cdn.freesound.org/previews/379/379982_5937039-hq.mp3",
  "file": "379982_Freesound_Taking_Out_Magazine_wav_by_mor.mp3",
  "title": "Taking Out Magazine.wav"
 },
 "383192": {
  "page": "https://freesound.org/people/Ittaisha/sounds/383192/",
  "hq": "https://cdn.freesound.org/previews/383/383192_3542674-hq.mp3",
  "file": "383192_Freesound_Church_Bell_by_Ittaisha.mp3",
  "title": "Church Bell"
 },
 "384880": {
  "page": "https://freesound.org/people/Ali_6868/sounds/384880/",
  "hq": "https://cdn.freesound.org/previews/384/384880_984733-hq.mp3",
  "file": "384880_Freesound_Right_Gravel_Footstep_5_by_Ali.mp3",
  "title": "Right Gravel Footstep 5"
 },
 "392482": {
  "page": "https://freesound.org/people/gpag1/sounds/392482/",
  "hq": "https://cdn.freesound.org/previews/392/392482_3268195-hq.mp3",
  "file": "392482_Freesound_Footsteps_tap_wav_by_gpag1.mp3",
  "title": "Footsteps tap.wav"
 },
 "399183": {
  "page": "https://freesound.org/people/janbezouska/sounds/399183/",
  "hq": "https://cdn.freesound.org/previews/399/399183_3287894-hq.mp3",
  "file": "399183_Freesound_Major_punch_by_janbezouska.mp3",
  "title": "Major punch"
 },
 "405504": {
  "page": "https://freesound.org/people/LilMati/sounds/405504/",
  "hq": "https://cdn.freesound.org/previews/405/405504_6142149-hq.mp3",
  "file": "405504_Freesound_Shotgun_Shot_01_wav_by_LilMati.mp3",
  "title": "Shotgun Shot 01.wav"
 },
 "408099": {
  "page": "https://freesound.org/people/LilMati/sounds/408099/",
  "hq": "https://cdn.freesound.org/previews/408/408099_6142149-hq.mp3",
  "file": "408099_Freesound_Shotgun_Shot_02_wav_by_LilMati.mp3",
  "title": "Shotgun Shot 02.wav"
 },
 "411567": {
  "page": "https://freesound.org/people/LilMati/sounds/411567/",
  "hq": "https://cdn.freesound.org/previews/411/411567_6142149-hq.mp3",
  "file": "411567_Freesound_Centerfire_Rifle_Gun_Shot_01_w.mp3",
  "title": "Centerfire Rifle Gun Shot 01.wav"
 },
 "416839": {
  "page": "https://freesound.org/people/tonsil5/sounds/416839/",
  "hq": "https://cdn.freesound.org/previews/416/416839_8247784-hq.mp3",
  "file": "416839_Freesound_Grunt1_Death_Pain_wav_by_tonsi.mp3",
  "title": "Grunt1 - Death Pain.wav"
 },
 "204607": {
  "page": "https://freesound.org/people/pikachu09/sounds/204607/",
  "hq": "https://cdn.freesound.org/previews/204/204607_3439254-hq.mp3",
  "file": "204607_Freesound_Monster_Snarl_by_pikachu09.mp3",
  "title": "Monster Snarl"
 },
 "427598": {
  "page": "https://freesound.org/people/michorvath/sounds/427598/",
  "hq": "https://cdn.freesound.org/previews/427/427598_3094998-hq.mp3",
  "file": "427598_Freesound_AR15_pistol_shot_by_michorvath.mp3",
  "title": "AR15 pistol shot"
 },
 "433858": {
  "page": "https://freesound.org/people/LilMati/sounds/433858/",
  "hq": "https://cdn.freesound.org/previews/433/433858_6142149-hq.mp3",
  "file": "433858_Freesound_Rifle_Gun_Shot_01_wav_by_LilMa.mp3",
  "title": "Rifle Gun Shot 01.wav"
 },
 "443258": {
  "page": "https://freesound.org/people/LilMati/sounds/443258/",
  "hq": "https://cdn.freesound.org/previews/443/443258_6142149-hq.mp3",
  "file": "443258_Freesound_Retro_Coin_05_wav_by_LilMati.mp3",
  "title": "Retro, Coin 05.wav"
 },
 "459981": {
  "page": "https://freesound.org/people/florianreichelt/sounds/459981/",
  "hq": "https://cdn.freesound.org/previews/459/459981_6253486-hq.mp3",
  "file": "459981_Freesound_Strong_Wind_by_florianreichelt.mp3",
  "title": "Strong Wind"
 },
 "464486": {
  "page": "https://freesound.org/people/elynch0901/sounds/464486/",
  "hq": "https://cdn.freesound.org/previews/464/464486_4814007-hq.mp3",
  "file": "464486_Freesound_Male_Grunting_In_Pain_by_elync.mp3",
  "title": "Male Grunting In Pain"
 },
 "473846": {
  "page": "https://freesound.org/people/LilMati/sounds/473846/",
  "hq": "https://cdn.freesound.org/previews/473/473846_6142149-hq.mp3",
  "file": "473846_Freesound_Shotgun_Shot_03_wav_by_LilMati.mp3",
  "title": "Shotgun Shot 03.wav"
 },
 "476117": {
  "page": "https://freesound.org/people/Sheyvan/sounds/476117/",
  "hq": "https://cdn.freesound.org/previews/476/476117_3248005-hq.mp3",
  "file": "476117_Freesound_Impact_Stone_by_Sheyvan.mp3",
  "title": "Impact: Stone"
 },
 "484036": {
  "page": "https://freesound.org/people/LilMati/sounds/484036/",
  "hq": "https://cdn.freesound.org/previews/484/484036_6142149-hq.mp3",
  "file": "484036_Freesound_Rifle_Gun_Shot_02_wav_by_LilMa.mp3",
  "title": "Rifle Gun Shot 02.wav"
 },
 "485421": {
  "page": "https://freesound.org/people/IENBA/sounds/485421/",
  "hq": "https://cdn.freesound.org/previews/485/485421_9616576-hq.mp3",
  "file": "485421_Freesound_Footsteps_on_wood_floor_by_IEN.mp3",
  "title": "Footsteps on wood floor"
 },
 "505831": {
  "page": "https://freesound.org/people/jedg/sounds/505831/",
  "hq": "https://cdn.freesound.org/previews/505/505831_4024739-hq.mp3",
  "file": "505831_Freesound_Footsteps_outdoors_gravel_wav_.mp3",
  "title": "Footsteps outdoors gravel.wav"
 },
 "506514": {
  "page": "https://freesound.org/people/LilMati/sounds/506514/",
  "hq": "https://cdn.freesound.org/previews/506/506514_6142149-hq.mp3",
  "file": "506514_Freesound_Monster_AAH_by_LilMati.mp3",
  "title": "Monster AAH!"
 },
 "513694": {
  "page": "https://freesound.org/people/kasparsj/sounds/513694/",
  "hq": "https://cdn.freesound.org/previews/513/513694_914915-hq.mp3",
  "file": "513694_Freesound_impact_stone_heavy_wav_by_kasp.mp3",
  "title": "impact-stone-heavy.wav"
 },
 "515624": {
  "page": "https://freesound.org/people/mrickey13/sounds/515624/",
  "hq": "https://cdn.freesound.org/previews/515/515624_6769489-hq.mp3",
  "file": "515624_Freesound_PlayerHurt2_by_mrickey13.mp3",
  "title": "PlayerHurt2"
 },
 "518155": {
  "page": "https://freesound.org/people/Lukeo135/sounds/518155/",
  "hq": "https://cdn.freesound.org/previews/518/518155_9271584-hq.mp3",
  "file": "518155_Freesound_Zombie_Bite_by_Lukeo135.mp3",
  "title": "Zombie Bite"
 },
 "521588": {
  "page": "https://freesound.org/people/Fission9/sounds/521588/",
  "hq": "https://cdn.freesound.org/previews/521/521588_9395330-hq.mp3",
  "file": "521588_Freesound_Hiking_Boot_Footsteps_on_Grave.mp3",
  "title": "Hiking Boot Footsteps on Gravel"
 },
 "521589": {
  "page": "https://freesound.org/people/Fission9/sounds/521589/",
  "hq": "https://cdn.freesound.org/previews/521/521589_9395330-hq.mp3",
  "file": "521589_Freesound_Hiking_Boot_Footsteps_on_Woode.mp3",
  "title": "Hiking Boot Footsteps on Wooden Planks"
 },
 "524738": {
  "page": "https://freesound.org/people/LilMati/sounds/524738/",
  "hq": "https://cdn.freesound.org/previews/524/524738_6142149-hq.mp3",
  "file": "524738_Freesound_Sniper_Rifle_Instant_Kill_Shot.mp3",
  "title": "Sniper Rifle Instant Kill Shots 02"
 },
 "524739": {
  "page": "https://freesound.org/people/LilMati/sounds/524739/",
  "hq": "https://cdn.freesound.org/previews/524/524739_6142149-hq.mp3",
  "file": "524739_Freesound_Sniper_Rifle_Instant_Kill_Shot.mp3",
  "title": "Sniper Rifle Instant Kill Shots 01"
 },
 "528834": {
  "page": "https://freesound.org/people/magnuswaker/sounds/528834/",
  "hq": "https://cdn.freesound.org/previews/528/528834_11537497-hq.mp3",
  "file": "528834_Freesound_Meaty_Splosh_by_magnuswaker.mp3",
  "title": "Meaty Splosh"
 },
 "547209": {
  "page": "https://freesound.org/people/MrFossy/sounds/547209/",
  "hq": "https://cdn.freesound.org/previews/547/547209_129727-hq.mp3",
  "file": "547209_Freesound_Voice_AdultMale_PainGrunts_09_.mp3",
  "title": "Voice_AdultMale_PainGrunts_09.wav"
 },
 "555420": {
  "page": "https://freesound.org/people/tonsil5/sounds/555420/",
  "hq": "https://cdn.freesound.org/previews/555/555420_8247784-hq.mp3",
  "file": "555420_Freesound_Zombie_Hit_1_wav_by_tonsil5.mp3",
  "title": "Zombie Hit 1.wav"
 },
 "555426": {
  "page": "https://freesound.org/people/tonsil5/sounds/555426/",
  "hq": "https://cdn.freesound.org/previews/555/555426_8247784-hq.mp3",
  "file": "555426_Freesound_Zombie_Pain_5_wav_by_tonsil5.mp3",
  "title": "Zombie Pain 5.wav"
 },
 "569356": {
  "page": "https://freesound.org/people/MVMTech/sounds/569356/",
  "hq": "https://cdn.freesound.org/previews/569/569356_2496360-hq.mp3",
  "file": "569356_Freesound_Church_Bell_wav_by_MVMTech.mp3",
  "title": "Church Bell.wav"
 },
 "579531": {
  "page": "https://freesound.org/people/coolabc/sounds/579531/",
  "hq": "https://cdn.freesound.org/previews/579/579531_12805569-hq.mp3",
  "file": "579531_Freesound_PPSh_Shooting_wav_by_coolabc.mp3",
  "title": "PPSh Shooting.wav"
 },
 "608804": {
  "page": "https://freesound.org/people/KeenanAXQuinn/sounds/608804/",
  "hq": "https://cdn.freesound.org/previews/608/608804_13131593-hq.mp3",
  "file": "608804_Freesound_Headshot_wav_by_KeenanAXQuinn.mp3",
  "title": "Headshot.wav"
 },
 "614674": {
  "page": "https://freesound.org/people/Sticks5611/sounds/614674/",
  "hq": "https://cdn.freesound.org/previews/614/614674_11254092-hq.mp3",
  "file": "614674_Freesound_Zombie_attack_Noise_wav_by_Sti.mp3",
  "title": "Zombie attack Noise.wav"
 },
 "683186": {
  "page": "https://freesound.org/people/Shark_Anthony/sounds/683186/",
  "hq": "https://cdn.freesound.org/previews/683/683186_3692246-hq.mp3",
  "file": "683186_Freesound_357_Magnum_Revolver_Gunshot_by.mp3",
  "title": "357 Magnum Revolver Gunshot"
 },
 "699699": {
  "page": "https://freesound.org/people/magnuswaker/sounds/699699/",
  "hq": "https://cdn.freesound.org/previews/699/699699_11537497-hq.mp3",
  "file": "699699_Freesound_Skull_Shot_by_magnuswaker.mp3",
  "title": "Skull Shot"
 },
 "717771": {
  "page": "https://freesound.org/people/1bob/sounds/717771/",
  "hq": "https://cdn.freesound.org/previews/717/717771_11611892-hq.mp3",
  "file": "717771_Freesound_victory_chime_by_1bob.mp3",
  "title": "victory chime"
 },
 "735168": {
  "page": "https://freesound.org/people/Irolan/sounds/735168/",
  "hq": "https://cdn.freesound.org/previews/735/735168_737651-hq.mp3",
  "file": "735168_Freesound_Item_Pickup_Chime_by_Irolan.mp3",
  "title": "Item Pickup Chime"
 },
 "75162": {
  "page": "https://freesound.org/people/nigelcoop/sounds/75162/",
  "hq": "https://cdn.freesound.org/previews/75/75162_1088850-hq.mp3",
  "file": "75162_Freesound_crow_wav_by_nigelcoop.mp3",
  "title": "crow.wav"
 },
 "754438": {
  "page": "https://freesound.org/people/OwNathan/sounds/754438/",
  "hq": "https://cdn.freesound.org/previews/754/754438_9049009-hq.mp3",
  "file": "754438_Freesound_Zombie_Groan_0_by_OwNathan.mp3",
  "title": "Zombie Groan 0"
 },
 "773873": {
  "page": "https://freesound.org/people/MrGungus/sounds/773873/",
  "hq": "https://cdn.freesound.org/previews/773/773873_15468302-hq.mp3",
  "file": "773873_Freesound_shotgun_shoot_by_MrGungus.mp3",
  "title": "shotgun shoot"
 },
 "784301": {
  "page": "https://freesound.org/people/SecureSubset/sounds/784301/",
  "hq": "https://cdn.freesound.org/previews/784/784301_16752880-hq.mp3",
  "file": "784301_Freesound_Footsteps_on_Stone_Variations_.mp3",
  "title": "Footsteps on Stone - Variations"
 },
 "789222": {
  "page": "https://freesound.org/people/modusmogulus/sounds/789222/",
  "hq": "https://cdn.freesound.org/previews/789/789222_15956618-hq.mp3",
  "file": "789222_Freesound_Fly_by_whiz_SFX_subsonic_by_mo.mp3",
  "title": "Fly-by whiz SFX (subsonic)"
 },
 "812363": {
  "page": "https://freesound.org/people/CuboRodante/sounds/812363/",
  "hq": "https://cdn.freesound.org/previews/812/812363_17517436-hq.mp3",
  "file": "812363_Freesound_Knocking_once_on_wood_single_f.mp3",
  "title": "Knocking once on wood, single footstep"
 },
 "813115": {
  "page": "https://freesound.org/people/qubodup/sounds/813115/",
  "hq": "https://cdn.freesound.org/previews/813/813115_71257-hq.mp3",
  "file": "813115_Freesound_Crow_Caw_by_qubodup.mp3",
  "title": "Crow Caw"
 },
 "827323": {
  "page": "https://freesound.org/people/qubodup/sounds/827323/",
  "hq": "https://cdn.freesound.org/previews/827/827323_71257-hq.mp3",
  "file": "827323_Freesound_Short_Dog_Bark_by_qubodup.mp3",
  "title": "Short Dog Bark"
 },
 "855248": {
  "page": "https://freesound.org/people/qubodup/sounds/855248/",
  "hq": "https://cdn.freesound.org/previews/855/855248_71257-hq.mp3",
  "file": "855248_Freesound_Real_Bullet_Flyby_Sound_by_qub.mp3",
  "title": "Real Bullet Flyby Sound"
 },
 "855654": {
  "page": "https://freesound.org/people/ser%C3%B8ut%C5%8Dnin--depriv%C9%99d/sounds/855654/",
  "hq": "https://cdn.freesound.org/previews/855/855654_7157894-hq.mp3",
  "file": "855654_Freesound_An_automatic_rifle_being_shot_.mp3",
  "title": "An automatic rifle being shot once // punchy sounding"
 }
}
KENNEY_FILES = [
 "impact-sounds/Audio/footstep_grass_000.ogg",
 "impact-sounds/Audio/footstep_grass_001.ogg",
 "impact-sounds/Audio/footstep_grass_002.ogg",
 "impact-sounds/Audio/footstep_grass_003.ogg",
 "impact-sounds/Audio/footstep_grass_004.ogg",
 "rpg-audio/Audio/cloth4.ogg",
 "rpg-audio/Audio/handleSmallLeather.ogg"
]

SR = 44100
ROOT = os.environ.get("OPLOO_AUDIO_SRC", "D:/hermes/cache/scratch/audio_dl")
FS = ROOT + "/fs"
OUT = os.environ.get("OPLOO_AUDIO_OUT", "Game/Assets/Oploo/Audio")
meta = {}

def REINDEX(src_root):
    """Locate downloaded freesound previews under <src_root>/fs/<id>_*.mp3."""
    meta.clear()
    for _id, _m in FREESOUND.items():
        _hits = glob.glob(src_root + "/fs/" + _id + "_*.mp3")
        if _hits:
            meta[_id] = dict(_m, file=_hits[0])

def fetch_all(src_root):
    """Download the CC0 sources: freesound public HQ preview MP3s and Kenney.nl pack zips."""
    import zipfile, urllib.request, time
    UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/124 Safari/537.36"
    def get(url, ref="https://freesound.org/"):
        req = urllib.request.Request(url, headers={"User-Agent": UA, "Referer": ref})
        return urllib.request.urlopen(req, timeout=120).read()
    os.makedirs(src_root + "/fs", exist_ok=True)
    for sid, m in FREESOUND.items():
        dest = src_root + "/fs/" + m["file"]
        if os.path.exists(dest):
            continue
        try:
            open(dest, "wb").write(get(m["hq"]))
            print("fetched freesound", sid, m["title"])
        except Exception as e:
            print("FAIL freesound", sid, e)
        time.sleep(0.3)
    for pack in ("impact-sounds", "rpg-audio"):
        d = src_root + "/kenney/" + pack
        if os.path.isdir(d):
            continue
        try:
            hid = ("assets/" + pack).encode().hex()
            j = json.loads(get("https://kenney.nl/download-link/" + hid, "https://kenney.nl/assets/" + pack))
            data = get(j["url"], "https://kenney.nl/assets/" + pack)
            os.makedirs(src_root + "/kenney", exist_ok=True)
            z = src_root + "/kenney/" + pack + ".zip"
            open(z, "wb").write(data)
            zipfile.ZipFile(z).extractall(d)
            print("fetched kenney", pack, len(data))
        except Exception as e:
            print("FAIL kenney", pack, e)

def decode(path):
    p = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"],
                       stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    if p.returncode != 0 or not p.stdout:
        raise RuntimeError("decode failed: %s %s" % (path, p.stderr[-200:]))
    return np.frombuffer(p.stdout, dtype=np.float32).astype(np.float64)

def smooth_env(x, ms=5.0):
    w = max(1, int(SR * ms / 1000))
    return np.convolve(np.abs(x), np.ones(w) / w, mode="same")

def trim(x, thr_db=-40.0, pad_pre=0.005, pad_post=0.06, max_len=None, start=0.0, window=None):
    if start > 0:
        x = x[int(start * SR):]
    if window is not None:
        x = x[:int(window * SR)]
    env = smooth_env(x)
    pk = env.max()
    idx = np.where(env > pk * 10 ** (thr_db / 20))[0]
    if len(idx) == 0:
        return x
    a = max(0, idx[0] - int(pad_pre * SR))
    b = min(len(x), idx[-1] + int(pad_post * SR))
    y = x[a:b]
    if max_len is not None and len(y) > int(max_len * SR):
        y = y[:int(max_len * SR)]
    return y

def fade(y, fin=0.003, fout=0.012):
    n_in, n_out = int(fin * SR), int(fout * SR)
    y = y.copy()
    if n_in > 1 and len(y) > n_in:
        y[:n_in] *= np.linspace(0, 1, n_in)
    if n_out > 1 and len(y) > n_out:
        y[-n_out:] *= np.linspace(1, 0, n_out)
    return y

def loop_xfade(x, length, xf=1.0):
    L, X = int(length * SR), int(xf * SR)
    seg = x[:L + X].copy()
    t = np.linspace(0, np.pi / 2, X)
    out = seg[:L].copy()
    out[:X] = seg[:X] * np.sin(t) + seg[L:L + X] * np.cos(t)
    return out

def finish(y, peak_db, fin=0.003, fout=0.012):
    y = y - y.mean()
    y = fade(y, fin, fout)
    y = y - y.mean()
    pk = np.abs(y).max()
    target = 10 ** (peak_db / 20)
    y = y * (target / pk)
    # safety clip guard
    y = np.clip(y, -1.0, 1.0)
    return y

def write_wav(path, y):
    pcm = np.round(y * 32767.0).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(pcm.tobytes())

def src(spec):
    if isinstance(spec, str) and spec.startswith("fs:"):
        return meta[spec[3:]]["file"]
    if isinstance(spec, str) and spec.startswith("k:"):
        return ROOT + "/kenney/" + spec[2:]
    raise ValueError(spec)

def proc(job):
    fn, spec, kind, kw = job
    x = decode(src(spec))
    if kind == "clip":
        y = trim(x, **kw.get("t", {}))
    elif kind == "loop":
        x = x[int(kw["start"] * SR):]
        y = loop_xfade(x, kw["length"], kw.get("xf", 1.0))
    elif kind == "whole":
        y = x
    y = finish(y, kw["peak"], kw.get("fin", 0.003), kw.get("fout", 0.012))
    path = OUT + "/" + fn
    write_wav(path, y)
    p = decode(path)
    rms = 20 * np.log10(np.sqrt((p ** 2).mean()) + 1e-12)
    sp = np.abs(np.fft.rfft(p[:min(len(p), SR * 4)])) ** 2
    fr = np.fft.rfftfreq(min(len(p), SR * 4), 1 / SR)
    low = float(sp[fr < 150].sum() / (sp.sum() + 1e-12))
    print("%-22s %5.2fs peak=%5.1f rms=%5.1f low150=%.2f %6.0fHz %6dB" % (
        fn, len(p) / SR, 20 * np.log10(np.abs(p).max() + 1e-12), rms, low,
        float((sp * fr).sum() / (sp.sum() + 1e-12)), os.path.getsize(path)))

JOBS = [
    # ---------- guns (dry single shots, -1 dBFS) ----------
    ("gun_pistol_1.wav", "fs:371440", "clip", dict(peak=-1.0)),
    ("gun_pistol_2.wav", "fs:683186", "clip", dict(peak=-1.0)),
    ("gun_pistol_3.wav", "fs:427598", "clip", dict(peak=-1.0)),
    ("gun_smg_1.wav", "fs:258198", "clip", dict(peak=-1.0)),
    ("gun_smg_2.wav", "fs:579531", "clip", dict(peak=-1.0)),
    ("gun_smg_3.wav", "fs:855654", "clip", dict(peak=-1.0)),
    ("gun_shotgun_1.wav", "fs:405504", "clip", dict(peak=-1.0)),
    ("gun_shotgun_2.wav", "fs:473846", "clip", dict(peak=-1.0)),
    ("gun_shotgun_3.wav", "fs:408099", "clip", dict(peak=-1.0)),
    ("gun_shotgun_4.wav", "fs:773873", "clip", dict(peak=-1.0)),
    ("gun_rifle_1.wav", "fs:433858", "clip", dict(peak=-1.0)),
    ("gun_rifle_2.wav", "fs:484036", "clip", dict(peak=-1.0)),
    ("gun_lmg_1.wav", "fs:212607", "clip", dict(peak=-1.0)),
    ("gun_lmg_2.wav", "fs:122103", "clip", dict(peak=-1.0)),
    ("gun_sniper_1.wav", "fs:163460", "clip", dict(peak=-1.0)),
    ("gun_sniper_2.wav", "fs:524739", "clip", dict(peak=-1.0)),
    ("gun_sniper_3.wav", "fs:524738", "clip", dict(peak=-1.0)),
    # ---------- zombie voices (-1 dBFS, 0.6-2 s) ----------
    ("zombie_voice_1.wav", "fs:754438", "clip", dict(peak=-1.0, t=dict(thr_db=-40, pad_post=0.08, max_len=2.0))),
    ("zombie_voice_2.wav", "fs:346626", "clip", dict(peak=-1.0, t=dict(thr_db=-40, pad_post=0.05, max_len=2.0))),
    ("zombie_voice_3.wav", "fs:346625", "clip", dict(peak=-1.0, t=dict(thr_db=-40, pad_post=0.05, max_len=2.0))),
    ("zombie_voice_4.wav", "fs:204611", "clip", dict(peak=-1.0, t=dict(thr_db=-40, pad_post=0.08, max_len=2.0))),
    ("zombie_voice_6.wav", "fs:204610", "clip", dict(peak=-1.0, t=dict(thr_db=-40, pad_post=0.08, max_len=2.0))),
    ("zombie_attack_1.wav", "fs:614674", "clip", dict(peak=-1.0, t=dict(thr_db=-40, pad_post=0.06, max_len=0.95))),
    ("zombie_attack_2.wav", "fs:518155", "clip", dict(peak=-1.0, t=dict(thr_db=-40, pad_post=0.06, max_len=0.95))),
    ("zombie_attack_3.wav", "fs:204607", "clip", dict(peak=-1.0, t=dict(start=0.35, window=1.0, thr_db=-38, pad_post=0.06, max_len=0.98))),
    # ---------- zombie hurt grunts (distinct from ambient moans and attack snarls) ----------
    ("zombie_hurt_1.wav", "fs:416839", "clip", dict(peak=-1.0, t=dict(window=0.75, thr_db=-38, pad_post=0.05, max_len=0.7))),
    ("zombie_hurt_2.wav", "fs:555426", "clip", dict(peak=-1.0, t=dict(thr_db=-40, pad_post=0.05, max_len=0.8))),
    # ---------- player hurt grunts (-1 dBFS) ----------
    ("hurt_grunt_1.wav", "fs:547209", "clip", dict(peak=-1.0, t=dict(thr_db=-40, pad_post=0.05))),
    ("hurt_grunt_2.wav", "fs:515624", "clip", dict(peak=-1.0, t=dict(thr_db=-40, pad_post=0.05))),
    ("hurt_grunt_3.wav", "fs:464486", "clip", dict(peak=-1.0, t=dict(thr_db=-40, pad_post=0.05))),
    ("hurt_grunt_4.wav", "fs:506514", "clip", dict(peak=-1.0, t=dict(thr_db=-40, pad_post=0.05))),
    # ---------- footsteps (-6 dBFS, short, non-tonal) ----------
    ("step_wood_1.wav", "fs:485421", "clip", dict(peak=-6.0, t=dict(start=0.78, window=0.6, thr_db=-38, max_len=0.45, pad_post=0.07))),
    ("step_wood_2.wav", "fs:485421", "clip", dict(peak=-6.0, t=dict(start=1.65, window=0.6, thr_db=-38, max_len=0.45, pad_post=0.07))),
    ("step_wood_3.wav", "fs:485421", "clip", dict(peak=-6.0, t=dict(start=2.45, window=0.6, thr_db=-38, max_len=0.45, pad_post=0.07))),
    ("step_wood_4.wav", "fs:485421", "clip", dict(peak=-6.0, t=dict(start=3.21, window=0.6, thr_db=-38, max_len=0.45, pad_post=0.07))),
    ("step_wood_7.wav", "fs:392482", "clip", dict(peak=-6.0, t=dict(window=0.6, thr_db=-38, max_len=0.45, pad_post=0.07))),
    ("step_paving_1.wav", "fs:272380", "clip", dict(peak=-6.0, t=dict(start=1.45, window=0.5, thr_db=-38, max_len=0.35, pad_post=0.07))),
    ("step_paving_2.wav", "fs:272380", "clip", dict(peak=-6.0, t=dict(start=2.01, window=0.5, thr_db=-38, max_len=0.35, pad_post=0.07))),
    ("step_paving_3.wav", "fs:272380", "clip", dict(peak=-6.0, t=dict(start=2.50, window=0.5, thr_db=-38, max_len=0.35, pad_post=0.07))),
    ("step_paving_4.wav", "fs:272380", "clip", dict(peak=-6.0, t=dict(start=2.99, window=0.5, thr_db=-38, max_len=0.35, pad_post=0.07))),
    ("step_paving_6.wav", "fs:784301", "clip", dict(peak=-6.0, t=dict(start=2.00, window=0.5, thr_db=-38, max_len=0.35, pad_post=0.07))),
    ("step_grass_1.wav", "k:impact-sounds/Audio/footstep_grass_000.ogg", "clip", dict(peak=-6.0, t=dict(thr_db=-36, max_len=0.35, pad_post=0.06))),
    ("step_grass_2.wav", "k:impact-sounds/Audio/footstep_grass_001.ogg", "clip", dict(peak=-6.0, t=dict(thr_db=-36, max_len=0.35, pad_post=0.06))),
    ("step_grass_3.wav", "k:impact-sounds/Audio/footstep_grass_002.ogg", "clip", dict(peak=-6.0, t=dict(thr_db=-36, max_len=0.35, pad_post=0.06))),
    ("step_grass_4.wav", "k:impact-sounds/Audio/footstep_grass_003.ogg", "clip", dict(peak=-6.0, t=dict(thr_db=-36, max_len=0.35, pad_post=0.06))),
    ("step_grass_5.wav", "k:impact-sounds/Audio/footstep_grass_004.ogg", "clip", dict(peak=-6.0, t=dict(thr_db=-36, max_len=0.35, pad_post=0.06))),
    ("step_gravel_1.wav", "fs:384880", "clip", dict(peak=-6.0, t=dict(thr_db=-38, max_len=0.45, pad_post=0.06))),
    ("step_gravel_3.wav", "fs:521588", "clip", dict(peak=-6.0, t=dict(start=0.80, window=0.45, thr_db=-38, max_len=0.45, pad_post=0.07))),
    ("step_gravel_4.wav", "fs:521588", "clip", dict(peak=-6.0, t=dict(start=1.50, window=0.5, thr_db=-38, max_len=0.45, pad_post=0.07))),
    ("step_gravel_5.wav", "fs:505831", "clip", dict(peak=-6.0, t=dict(start=0.80, window=0.55, thr_db=-38, max_len=0.45, pad_post=0.07))),
    ("step_gravel_6.wav", "fs:505831", "clip", dict(peak=-6.0, t=dict(start=1.29, window=0.55, thr_db=-38, max_len=0.45, pad_post=0.07))),
    ("step_gravel_7.wav", "fs:505831", "clip", dict(peak=-6.0, t=dict(start=2.18, window=0.55, thr_db=-38, max_len=0.45, pad_post=0.07))),
    # ---------- impacts / hits (-2 dBFS) ----------
    ("impact_stone_1.wav", "fs:513694", "clip", dict(peak=-2.0)),
    ("impact_stone_2.wav", "fs:476117", "clip", dict(peak=-2.0)),
    ("impact_stone_3.wav", "fs:350750", "clip", dict(peak=-2.0)),
    ("impact_soft_1.wav", "k:rpg-audio/Audio/handleSmallLeather.ogg", "clip", dict(peak=-2.0)),
    ("impact_soft_2.wav", "k:rpg-audio/Audio/cloth4.ogg", "clip", dict(peak=-2.0)),
    ("hit_flesh_1.wav", "fs:528834", "clip", dict(peak=-2.0)),
    ("hit_flesh_2.wav", "fs:555420", "clip", dict(peak=-2.0)),
    ("hit_flesh_3.wav", "fs:138480", "clip", dict(peak=-2.0)),
    ("headshot_1.wav", "fs:608804", "clip", dict(peak=-2.0)),
    ("headshot_2.wav", "fs:699699", "clip", dict(peak=-2.0)),
    # ---------- reload (optional) ----------
    ("reload_magout_1.wav", "fs:379982", "clip", dict(peak=-3.0)),
    ("reload_magin_1.wav", "fs:379977", "clip", dict(peak=-3.0)),
    ("reload_bolt_1.wav", "fs:204204", "clip", dict(peak=-3.0)),
    # ---------- pickups (-2 dBFS) ----------
    ("pickup_chime_1.wav", "fs:735168", "clip", dict(peak=-2.0, fout=0.04)),
    ("pickup_chime_2.wav", "fs:717771", "clip", dict(peak=-2.0)),
    ("pickup_chime_3.wav", "fs:443258", "clip", dict(peak=-2.0)),
    # ---------- ambience (-6 dBFS) ----------
    ("amb_wind_1.wav", "fs:135034", "whole", dict(peak=-6.0, fin=0.005, fout=0.005)),
    ("amb_wind_2.wav", "fs:459981", "loop", dict(peak=-6.0, start=4.0, length=20.0, xf=1.0, fin=0.005, fout=0.005)),
    ("amb_crow_1.wav", "fs:361470", "clip", dict(peak=-6.0, t=dict(thr_db=-40, pad_post=0.08), fout=0.02)),
    ("amb_crow_2.wav", "fs:813115", "clip", dict(peak=-6.0, t=dict(thr_db=-40, pad_post=0.08), fout=0.02)),
    ("amb_crow_3.wav", "fs:75162", "clip", dict(peak=-6.0, t=dict(thr_db=-40, pad_post=0.08), fout=0.02)),
    ("amb_dog_1.wav", "fs:277058", "clip", dict(peak=-6.0, t=dict(thr_db=-40, pad_post=0.08), fout=0.02)),
    ("amb_dog_2.wav", "fs:118964", "clip", dict(peak=-6.0, t=dict(thr_db=-40, pad_post=0.08), fout=0.02)),
    ("amb_dog_3.wav", "fs:827323", "clip", dict(peak=-6.0, t=dict(thr_db=-40, pad_post=0.08), fout=0.02)),
    ("amb_dog_4.wav", "fs:180977", "clip", dict(peak=-6.0, t=dict(start=0.0, thr_db=-38, pad_post=0.1, max_len=6.0), fout=0.1)),
    ("amb_bell_1.wav", "fs:383192", "clip", dict(peak=-6.0, t=dict(thr_db=-42, pad_post=0.15), fout=0.08)),
    ("amb_bell_2.wav", "fs:569356", "clip", dict(peak=-6.0, t=dict(thr_db=-42, pad_post=0.15), fout=0.08)),
    # ---------- bullet whiz (-3 dBFS) ----------
    ("bullet_whiz_1.wav", "fs:855248", "clip", dict(peak=-3.0)),
    ("bullet_whiz_2.wav", "fs:789222", "clip", dict(peak=-3.0)),
]

def main():
    global OUT
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", default=ROOT)
    ap.add_argument("--out", default=OUT)
    ap.add_argument("--fetch", action="store_true")
    ap.add_argument("only", nargs="*")
    a = ap.parse_args()
    ROOT_LOCAL = a.src
    globals()["ROOT"] = a.src
    globals()["FS"] = a.src + "/fs"
    REINDEX(a.src)
    if a.fetch:
        fetch_all(a.src)
        REINDEX(a.src)
    OUT = a.out
    only = a.only
    os.makedirs(OUT, exist_ok=True)
    for job in JOBS:
        if only and not any(o in job[0] for o in only):
            continue
        try:
            proc(job)
        except Exception as e:
            print("FAIL", job[0], e)


if __name__ == "__main__":
    main()
