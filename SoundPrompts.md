# 몰래 구운 맛 — 사운드 제작 프롬프트

- BGM: Suno / Udio 같은 음악 생성 AI용 (Style 칸에 붙여넣기, Instrumental 체크)
- 효과음: ElevenLabs Sound Effects 등 SFX 생성 AI용 (길이는 생성기 Duration에 입력)
- 프롬프트는 영어가 결과가 더 안정적이라 영어로 작성. 파일명은 Unity에 바로 넣을 이름.
- ★ = 꼭 필요, ☆ = 있으면 좋음

## 공통 스타일 (모든 BGM 앞에 붙이기)
```
cozy storybook fantasy, whimsical animal village bakery, warm and soft, acoustic, Ghibli-like, no vocals
```

---

## 1. BGM

| 파일명 | 우선 | 길이 | 프롬프트 |
|---|---|---|---|
| bgm_title.ogg | ★ | 1:30 루프 | `gentle music box and celesta intro, soft pizzicato strings, warm acoustic guitar, dreamy and nostalgic, bakery at dawn, 85 BPM, seamless loop` |
| bgm_village.ogg | ★ | 2:30 루프 | `cheerful cozy village theme, acoustic guitar, glockenspiel, light flute melody, soft accordion, walking pace, sunny afternoon, 100 BPM, seamless loop` |
| bgm_home.ogg | ★ | 2:00 루프 | `calm cozy bakery interior, soft piano, warm ukulele, light brushes on snare, relaxing and homey, smell of fresh bread, 80 BPM, seamless loop` |
| bgm_cafe.ogg | ☆ | 2:00 루프 | `light fluffy cafe jazz, soft upright bass, brushed drums, vibraphone, playful clarinet, cloud-like and airy, 95 BPM, seamless loop` |
| bgm_sneak.ogg | ★ | 2:00 루프 | `playful sneaky stealth music, tiptoeing pizzicato strings, bassoon, muted woodblock, cartoon heist, curious and slightly tense but cute, 90 BPM, seamless loop` |
| bgm_chase.ogg | ☆ | 0:45 루프 | `comic chase music, fast pizzicato and staccato woodwinds, xylophone runs, urgent but cute, cartoon panic, 140 BPM, seamless loop` |
| bgm_baking.ogg | ★ | 2:00 루프 | `upbeat rhythmic kitchen music, marimba, plucky strings, hand claps, shakers, focused and fun cooking minigame, 110 BPM, seamless loop` |
| bgm_ending.ogg | ★ | 2:30 | `emotional heartwarming finale, orchestral arrangement of a cozy village theme, piano, strings swell, glockenspiel, triumphant but gentle, sense of accomplishment, ends softly` |
| bgm_credits.ogg | ☆ | 2:30 | `soft gentle credits music, solo piano and acoustic guitar, warm nostalgic reflection, calm and thankful, slow 70 BPM` |

## 2. 환경음 (루프)

| 파일명 | 우선 | 길이 | 프롬프트 |
|---|---|---|---|
| amb_village.ogg | ☆ | 30초 루프 | `peaceful village outdoor ambience, distant songbirds, soft breeze through leaves, faint water fountain, no voices, seamless loop` |
| amb_river.ogg | ☆ | 20초 루프 | `gentle stream flowing over small rocks, calm babbling water, close perspective, seamless loop` |
| amb_fountain.ogg | ☆ | 15초 루프 | `small stone fountain water splashing softly, steady trickle, seamless loop` |
| amb_bakery.ogg | ☆ | 30초 루프 | `cozy bakery interior room tone, low warm oven hum, quiet clock ticking, faint kitchen clinks, seamless loop` |
| amb_hearth.ogg | ☆ | 20초 루프 | `wood-fired brick oven crackling fire, warm embers, soft low roar, seamless loop` |

## 3. 플레이어 / 이동

| 파일명 | 우선 | 길이 | 프롬프트 |
|---|---|---|---|
| sfx_step_dirt_01~04 | ★ | 0.3초 | `single small light footstep on soft dirt path, child-sized boot, cute game sfx` (4번 생성해서 변형으로 사용) |
| sfx_step_wood_01~04 | ★ | 0.3초 | `single small light footstep on hollow wooden bridge plank, child-sized boot` |
| sfx_step_stone_01~04 | ★ | 0.3초 | `single small light footstep on stone pavement, child-sized boot` |
| sfx_step_floor_01~04 | ★ | 0.3초 | `single small light footstep on indoor wooden floor, soft` |
| sfx_step_sneak_01~04 | ★ | 0.3초 | `very quiet careful tiptoe step on wooden floor, barely audible, sneaky` |
| sfx_interact.ogg | ★ | 0.3초 | `short soft cute pop, UI interaction confirm, bubbly, cozy game` |
| sfx_hide_in.ogg | ★ | 0.8초 | `small wooden cupboard door creaking open and closing quickly, someone squeezing inside, cartoon` |
| sfx_hide_out.ogg | ★ | 0.6초 | `small wooden cupboard door creak open, light hop out` |
| sfx_vent_enter.ogg | ★ | 1.2초 | `metal vent cover clanking open, small character crawling into a tight passage, cartoon` |
| sfx_vent_exit.ogg | ★ | 1.0초 | `crawling out of metal vent, cover clunk, light landing` |
| sfx_door_open.ogg | ★ | 0.8초 | `cozy wooden shop door opening, soft creak` |
| sfx_door_close.ogg | ★ | 0.6초 | `cozy wooden shop door closing, soft thud` |
| sfx_door_bell.ogg | ★ | 1.2초 | `small brass shop door bell jingling, bright and welcoming` |

## 4. 잠입

| 파일명 | 우선 | 길이 | 프롬프트 |
|---|---|---|---|
| sfx_siren_bell.ogg | ★ | 2.0초 | `cute cartoon alarm, little bell ringing rapidly mixed with a toy siren "wee-woo", comical not scary` |
| sfx_clue_pickup.ogg | ★ | 0.6초 | `picking up a small paper note, quick paper rustle, light sparkle` |
| sfx_guard_suspicious.ogg | ★ | 0.6초 | `curious cartoon question mark sting, rising wobbly woodwind note "hm?"` |
| sfx_guard_spotted.ogg | ★ | 0.8초 | `sudden cartoon exclamation sting, quick brass stab and cymbal tap, "gotcha!" moment, cute` |
| sfx_caught_reset.ogg | ☆ | 1.2초 | `soft cartoon whoosh and gentle descending chime, being sent back, playful failure` |
| sfx_bin_lid.ogg | ☆ | 0.5초 | `small metal trash bin lid wobbling and clanking shut` |
| sfx_steal_bread.ogg | ★ | 0.6초 | `quick sneaky swipe, grabbing a soft bread roll, cloth swoosh, mischievous` |
| sfx_scold.ogg | ☆ | 1.0초 | `small angry cartoon animal huff and grumble, comical scolding, no words` |

## 5. 제빵 미니게임

| 파일명 | 우선 | 길이 | 프롬프트 |
|---|---|---|---|
| sfx_ingredient_pick.ogg | ★ | 0.3초 | `light pick up sound, small soft object lifted, cute` |
| sfx_drop_flour.ogg | ★ | 0.6초 | `pouring flour into a ceramic bowl, soft powdery puff` |
| sfx_drop_water.ogg | ☆ | 0.6초 | `small splash of water poured into a bowl` |
| sfx_drop_butter.ogg | ☆ | 0.4초 | `soft butter cube plopping into a bowl` |
| sfx_drop_small.ogg | ☆ | 0.4초 | `sprinkling salt or sugar into a bowl, light grainy shake` |
| sfx_drop_cream.ogg | ☆ | 0.5초 | `squishy strawberry cream plop, soft and wet` |
| sfx_knead.ogg | ★ | 0.5초 | `squishy soft dough being pressed and kneaded, satisfying, close` |
| sfx_check_ok.ogg | ★ | 0.4초 | `bright short success ding, xylophone, rhythm game hit` |
| sfx_check_miss.ogg | ★ | 0.4초 | `soft dull wooden thunk, gentle miss, not harsh` |
| sfx_shape_roll.ogg | ★ | 0.8초 | `rolling pin rolling dough on a wooden board, smooth swish` |
| sfx_shape_point.ogg | ★ | 0.3초 | `small sparkle tick, checkpoint reached` |
| sfx_ferment_rise.ogg | ☆ | 1.0초 | `dough slowly puffing up, cartoon inflating "bwoop", soft and cute` |
| sfx_butter_fold.ogg | ☆ | 0.5초 | `folding a sheet of buttery dough over, soft slap and swish` |
| sfx_filling.ogg | ☆ | 0.7초 | `piping bag squeezing cream, squishy squirt` |
| sfx_oven_open.ogg | ★ | 0.8초 | `heavy oven door opening, metal hinge, warm whoosh of heat` |
| sfx_oven_close.ogg | ★ | 0.6초 | `oven door closing with a metal clunk` |
| sfx_oven_hit.ogg | ★ | 0.5초 | `perfect timing chime, bright bell with sparkle, crispy` |
| sfx_oven_miss.ogg | ★ | 0.6초 | `cartoon sizzle and small puff of smoke, slightly burnt, comical` |
| sfx_stage_fail.ogg | ★ | 1.0초 | `comic descending trombone wah-wah, cute failure` |
| sfx_bake_success.ogg | ★ | 2.0초 | `cheerful short fanfare, glockenspiel and strings, fresh bread is ready, triumphant and cozy` |
| sfx_bake_fail.ogg | ★ | 1.5초 | `funny failed result, rock-hard bread clunk on table followed by a goofy boing` |

## 6. 마을 / 퀘스트 / 시스템

| 파일명 | 우선 | 길이 | 프롬프트 |
|---|---|---|---|
| sfx_quest_accept.ogg | ★ | 1.0초 | `quest accepted jingle, short rising harp and bell, hopeful` |
| sfx_quest_complete.ogg | ★ | 1.8초 | `quest complete jingle, bright celebratory xylophone and strings, cozy` |
| sfx_recipe_learn.ogg | ★ | 1.5초 | `magical learning chime, sparkling celesta arpeggio, page glow` |
| sfx_notify.ogg | ★ | 0.4초 | `gentle notification pop, soft two-note chime` |
| sfx_coin_get.ogg | ★ | 0.5초 | `small coins clinking, cute reward` |
| sfx_buy.ogg | ★ | 0.7초 | `shop purchase, cash register ding and coin clink, cheerful` |
| sfx_stamp.ogg | ★ | 0.5초 | `rubber stamp pressed firmly on paper, satisfying thunk` |
| sfx_daily_complete.ogg | ☆ | 1.5초 | `daily task complete, short happy marimba jingle` |
| sfx_promote.ogg | ☆ | 0.8초 | `small cheerful whistle and pop, advertising success` |
| sfx_chair_up.ogg | ☆ | 0.6초 | `small wooden chair being stood back up, light clack` |
| sfx_find_item.ogg | ☆ | 0.8초 | `found a hidden item, twinkling sparkle sting` |

## 7. 펫 / 사진 / 꾸미기

| 파일명 | 우선 | 길이 | 프롬프트 |
|---|---|---|---|
| sfx_bait_place.ogg | ☆ | 0.5초 | `placing a small plate with bread on the grass, soft clink` |
| sfx_pet_eat.ogg | ☆ | 1.0초 | `tiny cute creature nibbling bread, small munching` |
| sfx_pet_befriend.ogg | ☆ | 1.5초 | `heartwarming friendship jingle, sparkles and a tiny happy squeak` |
| sfx_pet_hungry.ogg | ☆ | 0.8초 | `tiny plant creature tummy rumble and sad little whimper, cute` |
| sfx_pet_name_done.ogg | ☆ | 1.0초 | `cute confirm chime with a little leaf rustle` |
| sfx_camera_shutter.ogg | ☆ | 0.4초 | `vintage camera shutter click` |
| sfx_album_page.ogg | ☆ | 0.5초 | `thick photo album page turning` |
| sfx_equip.ogg | ☆ | 0.5초 | `soft fabric scarf swish, putting on clothes` |
| sfx_place_item.ogg | ☆ | 0.5초 | `placing a ceramic flower pot on wooden floor, soft thud` |

## 8. UI

| 파일명 | 우선 | 길이 | 프롬프트 |
|---|---|---|---|
| ui_hover.ogg | ★ | 0.1초 | `very subtle soft tick, UI hover, wooden` |
| ui_click.ogg | ★ | 0.2초 | `soft wooden button click, cozy game UI` |
| ui_back.ogg | ☆ | 0.2초 | `soft lower-pitched UI cancel click` |
| ui_page_turn.ogg | ★ | 0.5초 | `notebook paper page flip, light and quick` |
| ui_open.ogg | ☆ | 0.4초 | `soft paper panel slide open, whoosh` |
| ui_close.ogg | ☆ | 0.4초 | `soft paper panel slide close` |
| ui_type.ogg | ☆ | 0.1초 | `tiny soft typewriter key tap, cute` |
| ui_volume_test.ogg | ★ | 0.3초 | `single soft bell ding for volume preview` |

## 9. 타이틀 / 엔딩

| 파일명 | 우선 | 길이 | 프롬프트 |
|---|---|---|---|
| sfx_logo_appear.ogg | ☆ | 1.5초 | `magical logo reveal, bread puffing up "bwoop" followed by sparkling chime` |
| sfx_game_start.ogg | ★ | 1.5초 | `shop door bell jingle followed by a warm rising chime, start of an adventure` |
| sfx_name_confirm.ogg | ☆ | 1.0초 | `bright happy confirmation chime, gentle harp` |
| sfx_final_fanfare.ogg | ★ | 4.0초 | `grand but cozy fanfare, orchestral strings and glockenspiel, legendary bread completed, magical sparkle ending` |
| sfx_shop_open.ogg | ☆ | 3.0초 | `shop opening celebration, door bell ringing, small crowd of cute animals cheering and clapping` |
| sfx_ending_text.ogg | ☆ | 0.8초 | `soft gentle chime for text transition, dreamy` |

## 10. NPC 보이스 (말 없는 웅얼거림, 동물의 숲 스타일)

종마다 `npc_<종>_greet`(인사 1초)와 `npc_<종>_talk`(대화 반복용 0.15초 음절 3~4개) 두 개씩. 공통 앞부분:
`cute gibberish animal voice, Animal Crossing style babble, no real words, `

| 캐릭터 | 파일 접두어 | 프롬프트 뒷부분 |
|---|---|---|
| 몽실 (양) | npc_sheep | `soft fluffy gentle voice with a little "baa" quality, mid pitch` |
| 애옹 (검은 고양이) | npc_cat | `cool aloof small cat voice, slight meow inflection, mid-low pitch` |
| 라떼 (토끼) | npc_rabbit | `sweet bubbly bunny voice, quick and bright, high pitch` |
| 로지 (여우) | npc_fox | `elegant playful fox voice, sly and friendly, mid pitch` |
| 따끔이 (고슴도치) | npc_hedgehog | `tiny prickly grumpy squeaky voice, high pitch, short huffs` |
| 뚱땅 (고글 강아지) | npc_puppy | `energetic excited puppy voice, little woof inflection, mid-high pitch` |
| 꿈뻑 (부엉이) | npc_owl | `sleepy wise owl voice, slow soft "hoo" quality, low pitch` |
| 두두 (곰) | npc_bear | `big warm gentle bear voice, slow and rumbly, low pitch` |
| 와앙 (햄스터) | npc_hamster | `tiny fast chirpy hamster voice, cheeks full, very high pitch` |
| 밤톨 (다람쥐) | npc_squirrel | `quick chattering squirrel voice, lively, high pitch` |
| 대굴 (너구리) | npc_raccoon | `friendly round mischievous raccoon voice, chuckling, mid pitch` |

> 팁: talk 음절은 하나만 만들고 Unity에서 피치를 랜덤으로(±10%) 돌려 재생해도 충분해요.

---

**합계:** BGM 9 · 환경음 5 · 효과음 약 75 · NPC 보이스 22
