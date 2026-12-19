# Songs that can have word timing in Liftoff Lyrics

Word timing needs an enhanced LRC file: a tag such as `<00:12.34>` in front of each word of a line.
The mod reads those tags directly from a `.lrc` file in `BepInEx\plugins\LiftoffLyrics\Lyrics\`.
The mod also asks the online service lrcmux.dev for a word-synced copy when it finds a synced lyric.
So a song can get word timing in three ways: the mod gets it online by itself, a word-timed file can be
downloaded directly, or word-timed data can be converted into an enhanced LRC file. Each group is below.

There is no single complete list of every word-timed song on the internet. The online libraries below
hold more than 160 thousand word-timed songs. This list names every source and every song I could check
by name on 18 December 2026.

## 1. Word timing the mod gets by itself (lrcmux.dev)

The lookup asks `https://api.lrcmux.dev/get?artist=<artist>&title=<title>&duration=<seconds>&format=json`
after a synced lyric is found. The lrcmux.dev docs say its Deezer source has word-level sync for most
songs and its KuGou source has word-level sync for most songs; its YouTube Music source is line-synced or
plain text only. The mod keeps the word-synced answer when it has timed words and saves it as enhanced LRC
with `[ll-source:lrcmux.dev]`. The companion app then shows `Timing: word timing`.

Checked: 210 of 211 named songs returned level `word`.

| Artist | Song | lrcmux source |
| --- | --- | --- |
| 2Pac | Changes | Deezer |
| ABBA | Dancing Queen | Deezer |
| AC/DC | Back In Black | Deezer |
| Ace of Base | The Sign | KuGou |
| Adele | Hello | Deezer |
| Adele | Rolling in the Deep | Deezer |
| Adele | Someone Like You | Deezer |
| Aerosmith | Dream On | Deezer |
| Alan Walker | Faded | Deezer |
| Alanis Morissette | You Oughta Know | Deezer |
| Alice In Chains | Would? | Deezer |
| Amy Winehouse | Back to Black | Deezer |
| Amy Winehouse | Rehab | Deezer |
| Aqua | Barbie Girl | Deezer |
| Arctic Monkeys | 505 | Deezer |
| Arctic Monkeys | Do I Wanna Know? | Deezer |
| Aretha Franklin | Respect | Deezer |
| Avicii | Wake Me Up | Deezer |
| Avril Lavigne | Complicated | Deezer |
| Badfinger | Baby Blue | Deezer |
| Bee Gees | Stayin' Alive | Deezer |
| Beyonce | Halo | Deezer |
| Bill Withers | Ain't No Sunshine | Deezer |
| Billie Eilish | Happier Than Ever | Deezer |
| Billie Eilish | bad guy | Deezer |
| Billy Joel | Piano Man | Deezer |
| Black Sabbath | Paranoid | Deezer |
| Blink-182 | All the Small Things | Deezer |
| Blur | Song 2 | Deezer |
| Bob Dylan | Like a Rolling Stone | Deezer |
| Bob Marley & The Wailers | Three Little Birds | Deezer |
| Bon Iver | Skinny Love | Deezer |
| Bon Jovi | Livin' On A Prayer | Deezer |
| Bonnie Tyler | Total Eclipse of the Heart | Deezer |
| Boston | More Than a Feeling | Deezer |
| Breaking Benjamin | The Diary of Jane | Deezer |
| Bruno Mars | Just the Way You Are | Deezer |
| Bruno Mars | Locked Out of Heaven | Deezer |
| CHVRCHES | The Mother We Share | Deezer |
| Cage The Elephant | Cigarette Daydreams | Deezer |
| Calvin Harris | Summer | Deezer |
| Chappell Roan | Good Luck, Babe! | Deezer |
| Coldplay | Fix You | Deezer |
| Coldplay | The Scientist | Deezer |
| Coldplay | Yellow | KuGou |
| Coolio | Gangsta's Paradise | Deezer |
| Corona | The Rhythm of the Night | Deezer |
| Daft Punk | Around the World | Deezer |
| Daft Punk | Get Lucky | Deezer |
| Daft Punk | Harder, Better, Faster, Stronger | Deezer |
| Daft Punk | One More Time | Deezer |
| Darude | Sandstorm | KuGou |
| David Bowie | Heroes | Deezer |
| David Bowie | Space Oddity | Deezer |
| David Ferguson | The Housebuilding Song | KuGou |
| David Guetta | Titanium | Deezer |
| Death Cab for Cutie | I Will Follow You into the Dark | Deezer |
| Deep Purple | Smoke on the Water | KuGou |
| Def Leppard | Pour Some Sugar on Me | Deezer |
| Deftones | Change (In the House of Flies) | Deezer |
| Depeche Mode | Enjoy the Silence | KuGou |
| Dire Straits | Sultans of Swing | Deezer |
| Disturbed | Down with the Sickness | Deezer |
| Dr. Dre | Still D.R.E. | Deezer |
| Drake | God's Plan | Deezer |
| Dua Lipa | Levitating | Deezer |
| Eagles | Hotel California | KuGou |
| Earth, Wind & Fire | September | Deezer |
| Ed Sheeran | Perfect | Deezer |
| Ed Sheeran | Shape of You | Deezer |
| Eiffel 65 | Blue (Da Ba Dee) | Deezer |
| Elliott Smith | Between the Bars | Deezer |
| Elton John | Rocket Man | Deezer |
| Eminem | Lose Yourself | KuGou |
| Eminem | Stan | Deezer |
| Empire of the Sun | Walking on a Dream | Deezer |
| Europe | The Final Countdown | Deezer |
| Evanescence | Bring Me To Life | Deezer |
| Faithless | Insomnia | KuGou |
| Fall Out Boy | Sugar, We're Goin Down | Deezer |
| Fatboy Slim | Praise You | Deezer |
| Fleetwood Mac | Dreams | Deezer |
| Florence + The Machine | Dog Days Are Over | Deezer |
| Foo Fighters | Everlong | Deezer |
| Foster The People | Pumped Up Kicks | Deezer |
| Garbage | Only Happy When It Rains | Deezer |
| Glass Animals | Heat Waves | Deezer |
| Gnarls Barkley | Crazy | Deezer |
| Good Charlotte | The Anthem | Deezer |
| Gorillaz | Clint Eastwood | Deezer |
| Gorillaz | Feel Good Inc. | Deezer |
| Gotye | Somebody That I Used To Know | Deezer |
| Green Day | American Idiot | Deezer |
| Green Day | Boulevard of Broken Dreams | Deezer |
| Guns N' Roses | Sweet Child O' Mine | Deezer |
| Haddaway | What Is Love | KuGou |
| Hozier | Take Me to Church | Deezer |
| Imagine Dragons | Believer | Deezer |
| Iron Maiden | Run to the Hills | Deezer |
| Jeff Buckley | Hallelujah | Deezer |
| Jimi Hendrix | All Along the Watchtower | Deezer |
| Jimmy Eat World | The Middle | Deezer |
| John Denver | Take Me Home, Country Roads | Deezer |
| John Legend | All of Me | Deezer |
| John Lennon | Imagine | KuGou |
| Johnny Cash | Hurt | Deezer |
| Journey | Don't Stop Believin' | Deezer |
| Joy Division | Love Will Tear Us Apart | Deezer |
| Kansas | Carry On Wayward Son | Deezer |
| Kanye West | Stronger | Deezer |
| Kate Bush | Running Up That Hill | Deezer |
| Katy Perry | Firework | Deezer |
| Kavinsky | Nightcall | Deezer |
| Keane | Somewhere Only We Know | KuGou |
| Kendrick Lamar | HUMBLE. | Deezer |
| Kendrick Lamar | Not Like Us | Deezer |
| Kings of Leon | Sex on Fire | Deezer |
| Korn | Freak on a Leash | Deezer |
| Lady Gaga | Bad Romance | Deezer |
| Lana Del Rey | Video Games | Deezer |
| Led Zeppelin | Stairway to Heaven | Deezer |
| Leonard Cohen | Hallelujah | Deezer |
| Lewis Capaldi | Someone You Loved | Deezer |
| Limp Bizkit | Break Stuff | Deezer |
| Linkin Park | In The End | Deezer |
| Linkin Park | Numb | Deezer |
| Lou Reed | Walk on the Wild Side | Deezer |
| Lynyrd Skynyrd | Sweet Home Alabama | Deezer |
| M83 | Midnight City | Deezer |
| MGMT | Kids | Deezer |
| Mac DeMarco | Chamber Of Reflection | Deezer |
| Mark Ronson | Uptown Funk | Deezer |
| Maroon 5 | She Will Be Loved | Deezer |
| Marvin Gaye | What's Going On | Deezer |
| Massive Attack | Teardrop | Deezer |
| Men At Work | Down Under | Deezer |
| Metallica | Enter Sandman | Deezer |
| Metallica | Nothing Else Matters | Deezer |
| Michael Jackson | Billie Jean | Deezer |
| Miley Cyrus | Flowers | Deezer |
| Mitski | My Love Mine All Mine | Deezer |
| Moby | Porcelain | Deezer |
| Modest Mouse | Float On | Deezer |
| Mumford & Sons | Little Lion Man | Deezer |
| Muse | Starlight | Deezer |
| My Chemical Romance | Welcome to the Black Parade | Deezer |
| Natalie Imbruglia | Torn | KuGou |
| Neutral Milk Hotel | In the Aeroplane Over the Sea | Deezer |
| New Order | Blue Monday | Deezer |
| New Radicals | You Get What You Give | Deezer |
| Nickelback | How You Remind Me | Deezer |
| Nirvana | Smells Like Teen Spirit | Deezer |
| No Doubt | Don't Speak | KuGou |
| Oasis | Champagne Supernova | Deezer |
| Oasis | Don't Look Back in Anger | Deezer |
| Oasis | Wonderwall | KuGou |
| Of Monsters and Men | Little Talks | Deezer |
| Olivia Rodrigo | drivers license | Deezer |
| OneRepublic | Counting Stars | Deezer |
| Outkast | Hey Ya! | Deezer |
| Panic! At The Disco | I Write Sins Not Tragedies | Deezer |
| Papa Roach | Last Resort | Deezer |
| Paramore | Misery Business | Deezer |
| Pearl Jam | Black | Deezer |
| Peter Gabriel | Sledgehammer | Deezer |
| Pharrell Williams | Happy | Deezer |
| Phil Collins | In the Air Tonight | Deezer |
| Pink Floyd | Wish You Were Here | KuGou |
| Pixies | Where Is My Mind? | Deezer |
| Porter Robinson | Shelter | Deezer |
| Portishead | Glory Box | Deezer |
| Portugal. The Man | Feel It Still | Deezer |
| Prince | Purple Rain | Deezer |
| Queen | Bohemian Rhapsody | Deezer |
| R.E.M. | Losing My Religion | Deezer |
| Radiohead | Creep | Deezer |
| Radiohead | Karma Police | Deezer |
| Red Hot Chili Peppers | Californication | Deezer |
| Red Hot Chili Peppers | Can't Stop | Deezer |
| Rick Astley | Never Gonna Give You Up | Deezer |
| Rihanna | Umbrella | Deezer |
| Rocco DeLuca And The Burden | Crash of Worlds | Deezer |
| Rush | Tom Sawyer | KuGou |
| Sabrina Carpenter | Espresso | Deezer |
| Sam Smith | Stay With Me | Deezer |
| Simon & Garfunkel | The Sound of Silence | Deezer |
| Simple Minds | Don't You (Forget About Me) | KuGou |
| Sixpence None the Richer | Kiss Me | Deezer |
| Slipknot | Duality | Deezer |
| Smash Mouth | All Star | Deezer |
| Snow Patrol | Chasing Cars | Deezer |
| Soft Cell | Tainted Love | Deezer |
| Soundgarden | Black Hole Sun | Deezer |
| Stevie Wonder | Superstition | Deezer |
| Stone Temple Pilots | Plush | Deezer |
| Sublime | Santeria | Deezer |
| Sufjan Stevens | Chicago | Deezer |
| Sum 41 | In Too Deep | Deezer |
| Supertramp | Breakfast in America | Deezer |
| Survivor | Eye of the Tiger | KuGou |
| Swedish House Mafia | Don't You Worry Child | Deezer |
| System Of A Down | Chop Suey! | Deezer |
| Talking Heads | Once in a Lifetime | Deezer |
| Tame Impala | Let It Happen | Deezer |
| Tame Impala | The Less I Know The Better | Deezer |
| Tears For Fears | Everybody Wants To Rule The World | Deezer |
| Tears For Fears | Mad World | Deezer |
| The 1975 | Somebody Else | Deezer |
| The Beatles | Hey Jude | Deezer |
| The Beatles | Let It Be | Deezer |

Not word level in this check:
- Rage Against The Machine - Killing in the Name (line)

## 2. Download-ready word-timed files on lrc.red

lrc.red publishes line- and word-synced lyrics. Its stats page (as of 19 September 2026) lists 157,661
word-synced tracks out of 29,842,506. Search at `https://lrc.red/?q=<artist song>`. The page for a track
is `https://lrc.red/s/<ISRC>`. The file `https://lrc.red/s/<ISRC>.lrc` is enhanced LRC with `<mm:ss.xx>`
word tags, the same format the mod reads. Save it as `Artist - Song.lrc` in the mod's `Lyrics` folder.
The `.song.json` file for the same track shows `"level": "word"`.

Checked: 221 of 253 named songs are word-synced on lrc.red.

| Artist | Song | lrc.red track |
| --- | --- | --- |
| 2Pac | Changes | https://lrc.red/s/USIR10110269 |
| ABBA | Dancing Queen | https://lrc.red/s/SEAYD7601020 |
| AC/DC | Back In Black | https://lrc.red/s/AUAP08000046 |
| Ace of Base | The Sign | https://lrc.red/s/SEVJH0803404 |
| Adele | Hello | https://lrc.red/s/GBBKS1500214 |
| Adele | Rolling in the Deep | https://lrc.red/s/GBBKS1000335 |
| Adele | Someone Like You | https://lrc.red/s/GBBKS1000351 |
| Aerosmith | Dream On | https://lrc.red/s/USSM19700514 |
| Alan Walker | Faded | https://lrc.red/s/NOG841549010 |
| Alanis Morissette | You Oughta Know | https://lrc.red/s/USMV29900091 |
| Alice In Chains | Would? | https://lrc.red/s/USSM19200614 |
| Amy Winehouse | Back to Black | https://lrc.red/s/GBUM70604698 |
| Amy Winehouse | Rehab | https://lrc.red/s/GBUM70603730 |
| Aqua | Barbie Girl | https://lrc.red/s/DKBKA9700403 |
| Arctic Monkeys | 505 | https://lrc.red/s/GBCEL0700074 |
| Arctic Monkeys | Do I Wanna Know? | https://lrc.red/s/GBCEL1300362 |
| Aretha Franklin | Respect | https://lrc.red/s/USAT21401485 |
| Avicii | Wake Me Up | https://lrc.red/s/SEUM71301326 |
| Avril Lavigne | Complicated | https://lrc.red/s/USAR10200016 |
| Bee Gees | Stayin' Alive | https://lrc.red/s/USRH10721057 |
| Billie Eilish | Happier Than Ever | https://lrc.red/s/USUM72105936 |
| Billie Eilish | bad guy | https://lrc.red/s/USUM71900764 |
| Billy Joel | Piano Man | https://lrc.red/s/USSM17300504 |
| Black Sabbath | Paranoid | https://lrc.red/s/GB5KW1601263 |
| Blink-182 | All the Small Things | https://lrc.red/s/USMC19959123 |
| Blur | Song 2 | https://lrc.red/s/GBAYE1400557 |
| Bob Dylan | Like a Rolling Stone | https://lrc.red/s/USSM19922509 |
| Bob Marley & The Wailers | Three Little Birds | https://lrc.red/s/USIR27700016 |
| Bon Iver | Skinny Love | https://lrc.red/s/US38Y0811503 |
| Bon Jovi | Livin' On A Prayer | https://lrc.red/s/USPR38619998 |
| Bonnie Tyler | Total Eclipse of the Heart | https://lrc.red/s/GBBBN8302012 |
| Boston | More Than a Feeling | https://lrc.red/s/USSM17600047 |
| Breaking Benjamin | The Diary of Jane | https://lrc.red/s/USHR11132877 |
| Bruno Mars | Just the Way You Are | https://lrc.red/s/USAT21206916 |
| Bruno Mars | Locked Out of Heaven | https://lrc.red/s/USAT21204492 |
| CHVRCHES | The Mother We Share | https://lrc.red/s/GBZN81300014 |
| Cage The Elephant | Cigarette Daydreams | https://lrc.red/s/USRC11301169 |
| Calvin Harris | Summer | https://lrc.red/s/GBARL1400296 |
| Chappell Roan | Good Luck, Babe! | https://lrc.red/s/USUG12401967 |
| Coldplay | Fix You | https://lrc.red/s/GBAYE1600179 |
| Coldplay | The Scientist | https://lrc.red/s/GBAYE1600192 |
| Coldplay | Yellow | https://lrc.red/s/GBAYE1600170 |
| Corona | The Rhythm of the Night | https://lrc.red/s/ITA199800041 |
| Daft Punk | Get Lucky | https://lrc.red/s/USQX91300108 |
| Daft Punk | Harder, Better, Faster, Stronger | https://lrc.red/s/GBDUW0000059 |
| Daft Punk | One More Time | https://lrc.red/s/GBDUW0000053 |
| Darude | Sandstorm | https://lrc.red/s/US23A2013237 |
| David Bowie | Heroes | https://lrc.red/s/USJT11700005 |
| David Bowie | Space Oddity | https://lrc.red/s/USJT11500041 |
| David Guetta | Titanium | https://lrc.red/s/GB28K1100036 |
| Death Cab for Cutie | I Will Follow You into the Dark | https://lrc.red/s/USAT21500059 |
| Def Leppard | Pour Some Sugar on Me | https://lrc.red/s/GBF088790147 |
| Deftones | Change (In the House of Flies) | https://lrc.red/s/USRE11600104 |
| Depeche Mode | Enjoy the Silence | https://lrc.red/s/GBAJH0600292 |
| Dire Straits | Sultans of Swing | https://lrc.red/s/GBUM72201768 |
| Dr. Dre | Still D.R.E. | https://lrc.red/s/USIR19905031 |
| Dua Lipa | Levitating | https://lrc.red/s/GBAHT1901299 |
| Eagles | Hotel California | https://lrc.red/s/USEE11300353 |
| Earth, Wind & Fire | September | https://lrc.red/s/USSM17800845 |
| Ed Sheeran | Perfect | https://lrc.red/s/GBAHS1700007 |
| Ed Sheeran | Shape of You | https://lrc.red/s/GBAHS1700003 |
| Eiffel 65 | Blue (Da Ba Dee) | https://lrc.red/s/ITT019810115 |
| Elliott Smith | Between the Bars | https://lrc.red/s/USKRS0326904 |
| Elton John | Rocket Man | https://lrc.red/s/GBUM71700184 |
| Eminem | Lose Yourself | https://lrc.red/s/US23A8556202 |
| Empire of the Sun | Walking on a Dream | https://lrc.red/s/AUEI10800039 |
| Europe | The Final Countdown | https://lrc.red/s/USSM18600692 |
| Evanescence | Bring Me To Life | https://lrc.red/s/USWU30200093 |
| Faithless | Insomnia | https://lrc.red/s/GBBXH9600001 |
| Fatboy Slim | Praise You | https://lrc.red/s/GBBMQ9900055 |
| Fleetwood Mac | Dreams | https://lrc.red/s/USWB11301111 |
| Florence + The Machine | Dog Days Are Over | https://lrc.red/s/GBUM70900209 |
| Foo Fighters | Everlong | https://lrc.red/s/USRW29600011 |
| Foster The People | Pumped Up Kicks | https://lrc.red/s/USSM11002931 |
| Garbage | Only Happy When It Rains | https://lrc.red/s/USGF19500403 |
| Glass Animals | Heat Waves | https://lrc.red/s/GBUM72000433 |
| Gnarls Barkley | Crazy | https://lrc.red/s/GBAHT0600202 |
| Good Charlotte | The Anthem | https://lrc.red/s/USSM10209827 |
| Gorillaz | Clint Eastwood | https://lrc.red/s/GBAYE0001408 |
| Gorillaz | Feel Good Inc. | https://lrc.red/s/GBAYE1400422 |
| Gotye | Somebody That I Used To Know | https://lrc.red/s/AUZS21100040 |
| Green Day | American Idiot | https://lrc.red/s/USRE11200334 |
| Green Day | Boulevard of Broken Dreams | https://lrc.red/s/USRE10401426 |
| Guns N' Roses | Sweet Child O' Mine | https://lrc.red/s/USGF18714809 |
| Haddaway | What Is Love | https://lrc.red/s/DEA410500401 |
| Hozier | Take Me to Church | https://lrc.red/s/IEACJ1300031 |
| Imagine Dragons | Believer | https://lrc.red/s/USUM71700626 |
| Iron Maiden | Run to the Hills | https://lrc.red/s/GBCHB1500187 |
| Jeff Buckley | Hallelujah | https://lrc.red/s/USSM19400915 |
| Jimi Hendrix | All Along the Watchtower | https://lrc.red/s/USQX90900890 |
| Jimmy Eat World | The Middle | https://lrc.red/s/USDW10110256 |
| John Denver | Take Me Home, Country Roads | https://lrc.red/s/USA370529726 |
| John Legend | All of Me | https://lrc.red/s/USSM11303954 |
| John Lennon | Imagine | https://lrc.red/s/GBAYE1000769 |
| Johnny Cash | Hurt | https://lrc.red/s/USDJ20200650 |
| Joy Division | Love Will Tear Us Apart | https://lrc.red/s/GBCRL1500086 |
| Kansas | Carry On Wayward Son | https://lrc.red/s/USSM17600874 |
| Kanye West | Stronger | https://lrc.red/s/USUM70741299 |
| Kate Bush | Running Up That Hill | https://lrc.red/s/GBAYE1800884 |
| Katy Perry | Firework | https://lrc.red/s/USCA21001262 |
| Kavinsky | Nightcall | https://lrc.red/s/FRS710900410 |
| Keane | Somewhere Only We Know | https://lrc.red/s/GBAAN0300664 |
| Kendrick Lamar | HUMBLE. | https://lrc.red/s/USUM71703085 |
| Kendrick Lamar | Not Like Us | https://lrc.red/s/USUG12400910 |
| Kings of Leon | Sex on Fire | https://lrc.red/s/USRC10800300 |
| Korn | Freak on a Leash | https://lrc.red/s/USSM10600799 |
| Lady Gaga | Bad Romance | https://lrc.red/s/USUM70918596 |
| Lana Del Rey | Video Games | https://lrc.red/s/GBUM71107964 |
| Led Zeppelin | Stairway to Heaven | https://lrc.red/s/USAT21207031 |
| Leonard Cohen | Hallelujah | https://lrc.red/s/USSM10026643 |
| Lewis Capaldi | Someone You Loved | https://lrc.red/s/DEUM71807062 |
| Limp Bizkit | Break Stuff | https://lrc.red/s/USIR19902309 |
| Linkin Park | In The End | https://lrc.red/s/USWB11201118 |
| Linkin Park | Numb | https://lrc.red/s/USWB11201135 |
| Lou Reed | Walk on the Wild Side | https://lrc.red/s/USRC17201948 |
| Lynyrd Skynyrd | Sweet Home Alabama | https://lrc.red/s/USMC17446153 |
| M83 | Midnight City | https://lrc.red/s/GB55H1100002 |
| MGMT | Kids | https://lrc.red/s/USSM10702135 |
| Mac DeMarco | Chamber Of Reflection | https://lrc.red/s/QMMZN1300568 |
| Mark Ronson | Uptown Funk | https://lrc.red/s/GBARL1401524 |
| Maroon 5 | She Will Be Loved | https://lrc.red/s/USJAY0300082 |
| Massive Attack | Teardrop | https://lrc.red/s/GBAAA9800322 |
| Men At Work | Down Under | https://lrc.red/s/AUSM08100002 |
| Metallica | Enter Sandman | https://lrc.red/s/QMKHM1900001 |
| Metallica | Nothing Else Matters | https://lrc.red/s/QMKHM1900008 |
| Michael Jackson | Billie Jean | https://lrc.red/s/USSM18200001 |
| Miley Cyrus | Flowers | https://lrc.red/s/USSM12209777 |
| Mitski | My Love Mine All Mine | https://lrc.red/s/USJ5G2335007 |
| Moby | Porcelain | https://lrc.red/s/GBAJH9900036 |
| Mumford & Sons | Little Lion Man | https://lrc.red/s/GBUM70909097 |
| Muse | Starlight | https://lrc.red/s/GBAHT1500284 |
| My Chemical Romance | Welcome to the Black Parade | https://lrc.red/s/USRE10602613 |
| Natalie Imbruglia | Torn | https://lrc.red/s/GBARL9700412 |
| Neutral Milk Hotel | In the Aeroplane Over the Sea | https://lrc.red/s/USMRG0316017 |
| New Order | Blue Monday | https://lrc.red/s/GBCRL1100216 |
| New Radicals | You Get What You Give | https://lrc.red/s/USMC19858327 |
| Nickelback | How You Remind Me | https://lrc.red/s/NLA320119533 |
| Nirvana | Smells Like Teen Spirit | https://lrc.red/s/USGF19942501 |
| Oasis | Champagne Supernova | https://lrc.red/s/GBAAW9500197 |
| Oasis | Wonderwall | https://lrc.red/s/GBAAW9500189 |
| Of Monsters and Men | Little Talks | https://lrc.red/s/USUM71119106 |
| Olivia Rodrigo | drivers license | https://lrc.red/s/USUG12004749 |
| OneRepublic | Counting Stars | https://lrc.red/s/USUM71301306 |
| Outkast | Hey Ya! | https://lrc.red/s/USAR12400497 |
| Panic! At The Disco | I Write Sins Not Tragedies | https://lrc.red/s/USAT22506014 |
| Papa Roach | Last Resort | https://lrc.red/s/USDW10021712 |
| Paramore | Misery Business | https://lrc.red/s/USAT21300089 |
| Pearl Jam | Black | https://lrc.red/s/USSM19100412 |
| Pharrell Williams | Happy | https://lrc.red/s/USQ4E1300686 |
| Phil Collins | In the Air Tonight | https://lrc.red/s/USAT21502121 |
| Pink Floyd | Wish You Were Here | https://lrc.red/s/GBN9Y1100088 |
| Pixies | Where Is My Mind? | https://lrc.red/s/USLS51442803 |
| Portishead | Glory Box | https://lrc.red/s/GBAQT9400066 |
| Portugal. The Man | Feel It Still | https://lrc.red/s/USAT21700438 |
| Prince | Purple Rain | https://lrc.red/s/USWB10001880 |
| Queen | Bohemian Rhapsody | https://lrc.red/s/GBUM71029604 |
| R.E.M. | Losing My Religion | https://lrc.red/s/USC4R1605373 |
| Radiohead | Creep | https://lrc.red/s/GBAYE9200070 |
| Radiohead | Karma Police | https://lrc.red/s/GBAYE9701368 |
| Rage Against The Machine | Killing in the Name | https://lrc.red/s/USSM19200317 |
| Red Hot Chili Peppers | Californication | https://lrc.red/s/USWB11402757 |
| Rick Astley | Never Gonna Give You Up | https://lrc.red/s/GBARL9300135 |
| Rihanna | Umbrella | https://lrc.red/s/USUM70736771 |
| Rush | Tom Sawyer | https://lrc.red/s/USMR18180103 |
| Sabrina Carpenter | Espresso | https://lrc.red/s/USUM72403305 |
| Sixpence None the Richer | Kiss Me | https://lrc.red/s/USEE19900312 |
| Slipknot | Duality | https://lrc.red/s/NLA321400554 |
| Smash Mouth | All Star | https://lrc.red/s/USIR19902220 |
| Snow Patrol | Chasing Cars | https://lrc.red/s/GBUM70600345 |
| Soft Cell | Tainted Love | https://lrc.red/s/GBF088100001 |
| Soundgarden | Black Hole Sun | https://lrc.red/s/USAM19400007 |
| Stevie Wonder | Superstition | https://lrc.red/s/USUM70847692 |
| Stone Temple Pilots | Plush | https://lrc.red/s/USAT21702683 |
| Sublime | Santeria | https://lrc.red/s/USGA19649253 |
| Sufjan Stevens | Chicago | https://lrc.red/s/US64G0501409 |
| Sum 41 | In Too Deep | https://lrc.red/s/USIR20110114 |
| Supertramp | Breakfast in America | https://lrc.red/s/USAM17900029 |
| Survivor | Eye of the Tiger | https://lrc.red/s/USVR19600010 |
| System Of A Down | Chop Suey! | https://lrc.red/s/USSM10107256 |
| Talking Heads | Once in a Lifetime | https://lrc.red/s/USWB10302437 |
| Tame Impala | Let It Happen | https://lrc.red/s/AUUM71500292 |
| Tame Impala | The Less I Know The Better | https://lrc.red/s/AUUM71500303 |
| Tears For Fears | Everybody Wants To Rule The World | https://lrc.red/s/GBF088590110 |
| Tears For Fears | Mad World | https://lrc.red/s/GBF088200040 |
| The 1975 | Somebody Else | https://lrc.red/s/GBK3W1500426 |
| The Beatles | Hey Jude | https://lrc.red/s/GBAYE0900596 |
| The Beatles | Let It Be | https://lrc.red/s/GBAYE0601713 |
| The Black Keys | Lonely Boy | https://lrc.red/s/USNO11500536 |
| The Cardigans | Lovefool | https://lrc.red/s/AUEM09700003 |
| The Chainsmokers | Closer | https://lrc.red/s/USQX91601347 |
| The Clash | Should I Stay or Should I Go | https://lrc.red/s/GBARL1200670 |
| The Cranberries | Zombie | https://lrc.red/s/USIR29400443 |
| The Doors | Riders on the Storm | https://lrc.red/s/USEE11200581 |
| The Fray | How to Save a Life | https://lrc.red/s/USSM11607403 |
| The Kid LAROI | Stay | https://lrc.red/s/USSM12103949 |
| The Killers | Mr. Brightside | https://lrc.red/s/USIR20400274 |
| The Lumineers | Ho Hey | https://lrc.red/s/USDMG1260805 |
| The Neighbourhood | Sweater Weather | https://lrc.red/s/USSM11300080 |
| The Notorious B.I.G. | Juicy | https://lrc.red/s/USBB40580846 |
| The Offspring | Pretty Fly (For a White Guy) | https://lrc.red/s/USSM19804199 |
| The Police | Every Breath You Take | https://lrc.red/s/GBAAM8300001 |
| The Prodigy | Firestarter | https://lrc.red/s/GBBKS9700080 |
| The Rolling Stones | Paint It, Black | https://lrc.red/s/USA171010213 |
| The Smiths | There Is a Light That Never Goes Out | https://lrc.red/s/GBCRL1300322 |
| The Strokes | Last Nite | https://lrc.red/s/USRC10100765 |
| The Verve | Bitter Sweet Symphony | https://lrc.red/s/GBAAA0400535 |
| The Weeknd | Blinding Lights | https://lrc.red/s/USUG11904206 |
| The White Stripes | Seven Nation Army | https://lrc.red/s/USVT10300001 |
| Three Days Grace | Animal I Have Become | https://lrc.red/s/USJI10600117 |
| Tool | Schism | https://lrc.red/s/USVR10100013 |
| Toto | Africa | https://lrc.red/s/USSM19801941 |
| Travis Scott | SICKO MODE | https://lrc.red/s/USSM11806660 |
| Underworld | Born Slippy | https://lrc.red/s/GBCGL9800026 |
| Vampire Weekend | A-Punk | https://lrc.red/s/GBBKS0700527 |
| Van Halen | Jump | https://lrc.red/s/USWB11403500 |
| Weezer | Buddy Holly | https://lrc.red/s/USGF19562907 |
| Wheatus | Teenage Dirtbag | https://lrc.red/s/USSM10008431 |
| Whitesnake | Here I Go Again | https://lrc.red/s/GB01A8700011 |
| Yellowcard | Ocean Avenue | https://lrc.red/s/USCA20300233 |
| a-ha | Take On Me | https://lrc.red/s/USWB11001072 |
| alt-J | Breezeblocks | https://lrc.red/s/GBZUZ1200067 |

Not found as word level in this check (line level, unsynced, or no name match):
- Badfinger - Baby Blue (line)
- Beyonce - Halo (no name match)
- Bill Withers - Ain't No Sunshine (no name match)
- Coolio - Gangsta's Paradise (no name match)
- Daft Punk - Around the World (none)
- David Ferguson - The Housebuilding Song (line)
- Deep Purple - Smoke on the Water (none)
- Disturbed - Down with the Sickness (no name match)
- Drake - God's Plan (no name match)
- Eminem - Stan (no name match)
- Fall Out Boy - Sugar, We're Goin Down (no name match)
- Journey - Don't Stop Believin' (no name match)
- Marvin Gaye - What's Going On (no name match)
- Modest Mouse - Float On (none)
- No Doubt - Don't Speak (no name match)
- Oasis - Don't Look Back in Anger (no name match)
- Peter Gabriel - Sledgehammer (line)
- Porter Robinson - Shelter (no name match)
- Red Hot Chili Peppers - Can't Stop (no name match)
- Rocco DeLuca And The Burden - Crash of Worlds (no name match)
- Sam Smith - Stay With Me (no name match)
- Simon & Garfunkel - The Sound of Silence (line)
- Simple Minds - Don't You (Forget About Me) (no name match)
- Swedish House Mafia - Don't You Worry Child (no name match)
- The Chemical Brothers - Galvanize (line)
- The Cure - Friday I'm In Love (no name match)
- The Who - Baba O'Riley (no name match)
- Tom Waits - I Hope That I Don't Fall in Love with You (no name match)
- U2 - With or Without You (no name match)
- Weezer - Say It Ain't So (no name match)
- Wham! - Careless Whisper (no name match)
- deadmau5 - Strobe (no name match)

## 3. Karalyr (52 word-timed songs, direct download)

Karalyr (`https://karalyr.com`) is an open community karaoke lyric database. Its API
`https://karalyr.com/api/get?artist_name=<artist>&track_name=<title>` returns field `syncedLyrics` with
enhanced LRC like `[00:50.26]<00:50.26>Risin <00:50.49>up, ...`, which the mod reads. The library page says
52 songs have karaoke lyrics; every one checked here has `has_word_timing: true`. Read routes allow 600
requests per 5 minutes.

| # | Artist | Song | Tier |
| --- | --- | --- | --- |
| 30 | Miso Davidovic | Trideset Pet | auto_aligned |
| 31 | Ana Nikolic | Nije mi 22 | auto_aligned |
| 32 | Mile Kitic | Luda Devojko | auto_aligned |
| 33 | Willie Nelson | Good Times | auto_aligned |
| 34 | cursedcry | Your Lips Are My Cigarette | auto_aligned |
| 35 | Sasa Matic | Ne Znam Ja Da Muski Poginem | auto_aligned |
| 36 | Ricchi E Poveri | Sarà perché ti amo (Thommys Popshow extra 17.12.1983) | auto_aligned |
| 37 | Affiance | Breaking the Habit | auto_aligned |
| 38 | Enes Begović | Ni Na Nebu, Ni Na Zemlji | auto_aligned |
| 39 | Oliver Dragojević | Pred Tvojim Vratima | auto_aligned |
| 40 | Saban Saulic | Uvenuce narcis beli | auto_aligned |
| 41 | Djogani | Ne veruj | auto_aligned |
| 42 | Magla Bend | Cini mi se | auto_aligned |
| 43 | RELJA X MAYA BEROVIC | HABIBI | auto_aligned |
| 44 | Devito | RocknRolla | auto_aligned |
| 45 | Riblja Čorba | Jedino moje (Audio 2004) | auto_aligned |
| 46 | Ana Kokic | Svejedno | auto_aligned |
| 47 | Breskvica | Cini | auto_aligned |
| 48 | Rasta | Tajland | auto_aligned |
| 49 | Crvena jabuka | Tvoga srca vrata | auto_aligned |
| 50 | Slavica Cukteras | Zvaces je mojim imenom | auto_aligned |
| 51 | Milica Pavlovic | Kucketina | auto_aligned |
| 52 | jigitz, Charlotte Plank | Car Crash | community |
| 53 | Survivor | Eye of the Tiger | community |
| 54 | Vaqif Mustafazadə | Sənmi Gözəlsən | community |
| 55 | COLONIA | Plamen od ljubavi | auto_aligned |
| 56 | used::honda | Ecosystem Bluff | community |
| 57 | used::honda | Zombie in the Smoke | community |
| 58 | used::honda | Next Trump | community |
| 59 | used::honda | 二つの低気圧 | community |
| 60 | used::honda | Where It Played | community |
| 61 | used::honda | Yield Slope | community |
| 62 | used::honda | Read The Tape | community |
| 63 | used::honda | Portside Civic Blues | community |
| 64 | used::honda | Two Frames Commentary | community |
| 65 | used::honda | Closed Bracket Doctrine | community |
| 66 | used::honda | 追加時間の渋谷 | community |
| 67 | used::honda | Ledger Faces | community |
| 68 | used::honda | Read Warning | community |
| 69 | used::honda | Capital Noise | community |
| 70 | used::honda | Pinholes After Midnight | community |
| 71 | used::honda | Terms Beyond Sight | community |
| 72 | used::honda | Passenger Full Stop | community |
| 73 | used::honda | Blank Side Liability | community |
| 74 | used::honda | Carbon Copy Mouth | community |
| 75 | used::honda | 経験料 Entrance Fee | community |
| 76 | used::honda | Backline Shibuya | community |
| 77 | used::honda | Silent Group Portrait | community |
| 78 | used::honda | Nets Without Hands | community |
| 79 | used::honda | 八分を返せ | community |
| 80 | used::honda | Protection Pending | community |
| 81 | used::honda | Next Trump (English) | community |

## 4. AMLL TTML DB (3,105 word-timed songs; convert before use)

The AMLL TTML DB (`https://github.com/amll-dev/amll-ttml-db`, CC0) is a community database of word-timed
lyrics. Its index has 3,518 entries and 3,105 unique songs. Most are Chinese, Japanese or Korean pop;
639 have English-letter artist and title. Search at https://amlldb.bikonoo.com/search.html.
The database has `.ttml`, `.eslrc`, `.yrc`, `.qrc`, `.lys` and `.lrc` files per song; the `.lrc` file is
line-synced only, so copy a word-timed format and convert it to enhanced LRC with a space and a
`<mm:ss.xx>` tag for each word. The mod ignores a tag placed inside one unbroken word, so a line whose
characters have tags but no spaces becomes one long word. The 639 English-letter songs are listed in
`docs/WORD-TIMED-AMLL.txt` with the database folder and id for each.

## 5. Other online sources that need conversion to enhanced LRC

| Source | What it has | Size | How to use it |
| --- | --- | --- | --- |
| LRCLIB word sync | `lyricsfile` YAML with word `start_ms` | about 7,000 records with a lyricsfile (5,000 with synced lyrics) in a July 2026 dump, out of about 35 million | free API, no key; convert the YAML word times to `<mm:ss.xx>` tags |
| Musixmatch RichSync | per-word timings for a large catalogue | no public count | unofficial converters output enhanced LRC; the official API is paid and its terms restrict copying and redistribution |
| Apple Music TTML | word and syllable timings | large; the AMLL DB `am-lyrics` folder holds some | convert TTML `span` begin and end times to `<mm:ss.xx>` tags |
| Unison (Better Lyrics) | community syllable/word TTML and LRC (`syncType: richsync`) | no count published | free API and ODbL dump; attribution required; not for commercial use; convert |
| Spicy Lyrics API | community syllable lyrics by Spotify id or ISRC | no count published | free API; convert |
| NetEase YRC | word/character timings | NetEase says a few million songs have word-by-word lyrics | official word-by-word endpoint; convert |
| QQ Music QRC | word/character timings | large | unofficial endpoints; QRC needs 3DES decryption; convert |
| KuGou KRC | word/character timings | large | unofficial endpoints; KRC needs XOR and zlib decoding; convert (lrcmux already wraps KuGou) |
| Kuwo LRCX, Migu MRC, PetitLyrics WSY | character/word timings | large | unofficial; convert |
| LyricsPlus, LiriQo, Lyricify Lyrics Helper | one endpoint over many of the above | aggregators | free tools; lyrics are distributed without permission from the rights holders |

For CJK songs these formats tag each character or syllable, not each English word. Put a space between the
tags so each unit becomes one word in the mod.

## 6. Research datasets with word-level timings

### JamendoLyrics (79 songs, Creative Commons)

Dataset: https://huggingface.co/datasets/jamendolyrics/jamendolyrics. Each song has word start and end
times in seconds (`annotations/words`). Metadata CSV: https://huggingface.co/datasets/jamendolyrics/jamendolyrics/blob/main/JamendoLyrics.csv

**English:** HILA - Give Me The Same; Quentin Hannappe - Keep On; Songwriterz - Back In Time; KINEMATIC - Peyote; Avercage - Embers; Colour Out - Falling Star; The.Madpix.Project - One Way Street; Wordsmith - The statement; Jason Miller - Crowdpleaser; Lower Loveday - Is It Right?; Pure Mids - The Leader; Ridgway - Fire Inside; Moon I mean - Wrong Concept; Slingshot miracle - Whistler; The RINN - Voices; Rxbyn - Bad Side; Tom Orlando - The One (feat Tina G); LUNABLIND - Vision; Explosive ear candy - Like The Sun; Cortez - Feel (Stripped)

**German:** Automatisch Gekommen - 1 Freak; Bukto - Bitte beweg dich nicht; Abendblau - Burn Out Man; KANGAROO MUSIQUE - Cafe Jenseitz Bebelstraße; Alice Tlustlos - Da wurdest du geboren; Dienstag ist Damensauna - Der Baum; D. - Der Musiker; Frank Wingenbach - dich gehen zu sehn.; Die Partysahnen - Die Revolution gehört Dir!; Patrouille - Drei Nüsse; Durch Dick und Dünn - Freifliegen; Andreas Jachmann - Fußabdrücke; Frank Wingenbach - Ich kann dich nicht vergessen; Zeugen der Leere - Intro [Pulsschlag]; Jonny M - Keine Lust; Heiko Sunfyah - Musik; Abendblau - Schnodderdodder; REH-TORTE - Sehnsucht-Unplugged; Shaney 23 - SHANEY 23 feat. G1NA G. x In den Strassen; Doromusis - Veränderung

**Spanish:** ALFONSO LUGO - Baila; DREAM TABÙ - Besando Sapos; VAGOS PERMANENTES - Caralibro; CLUB DESTINO - Pensando en ti; BRUNELA CROCHENCI - Diosa de la noche; CRIATURA - Disparan; NANDOMALO - Esencia; LOS ROMBOS - Fantasma; JhoyKing - Guayateo; BRUNELA CROCHENCI - Háblame (Talk to me); SUNDAYERS - Intentando Destacar; RICH DON JERI - La rumba del coronavirus; CORRIENTES - ¡Óyeme tiburón!; YUANAN J.A.R - Miedo; JAVIER GÓMEZ BELLO - Palabras; NACIDOS DE LA TIERRA - Quiero y Puedo; LIVING CAMBOYA - Sin miedo; FABIOS LA NUEVA EXPRESION DE LA CANCIÓN - te amo; WILSON WAY - Te Recuerdo; FAFARULO CALABAZA - Vente

**French:** EL MANU - Capotes à un Franc; I'M FRESH! YOU'RE PRETTY! - CHRISTMAS AVEC TOI; Quesabe - Confession; COOL CAVEMEN - Culture & Co.; LE NEZ TORDU - de bonne humeur; FLO - l'abandon; KPTN - Le musée d'air contemporain; LAW' - Les files d'attente; CYBERATTACK - Libre; LAW' - Mère nature; KOBZX2Z - Mes Larmes; AZUL - Pas que tes pas; MIDNIGHT PRÉFOU - Pluie d'entre deux saisons; CABBAC - POIGNEE DE MAIN; WASARU - Séculaire feat. Nÿme; DON VALDES - Tu sais Man; LÖHSTANA DAVID - Une Vie De Roi; RAOUL DE QSM - Le royaume des glous glous; LÉYÀK - En liberté

### MUSDB18 word alignment (45 songs, MIT annotation)

Dataset: https://zenodo.org/records/15547046 (45 per-song `*_align.csv` files, word-level English lyrics).
The audio is MUSDB18-HQ (https://zenodo.org/records/3338373).

Al James - Schoolboy Facination; AM Contra - Heart Peripheral; Angels In Amplifiers - I'm Alright; Ben Carrigan - We'll Talk About It All Tonight; BKS - Bulldozer; BKS - Too Much; Bobby Nobody - Stitch Up; Carlos Gonzalez - A Place For Us; Cristina Vane - So Easy; Forkupines - Semantics; Georgia Wonder - Siren; Girls Under Glass - We Feel Alright; Hollow Ground - Ill Fate; James Elder & Mark M Thompson - The English Actor; Juliet's Rescue - Heartbeats; Little Chicago's Finest - My Own; Louis Cressy Band - Good Time; Lyndsey Ollard - Catching Up; M.E.R.C. Music - Knockout; Moosmusic - Big Dummy Shake; Motor Tapes - Shore; Mu - Too Bright; Nerve 9 - Pray For The Rain; PR - Happy Daze; PR - Oh No; Punkdisco - Oral Hygiene; Raft Monk - Tiring; Secretariat - Borderline; Secretariat - Over The Top; Side Effects Project - Sing With Me; Signe Jakobsen - What Have You Done To Me; Skelpolu - Resurrection; Speak Softly - Broken Man; Speak Softly - Like Horses; The Doppler Shift - Atrophy; The Easton Ellises - Falcon 69; The Easton Ellises (Baumi) - SDRNR; The Long Wait - Dark Horses; The Mountaineering Club - Mallory; The Sunshine Garcia Band - For I Am The Moon; Timboz - Pony; Tom McKenzie - Directions; Triviul feat. The Fiend - Widow; We Fell From The Sky - Not You; Zeno - Signs

## 7. Already word-timed on this PC

These files in `BepInEx\plugins\LiftoffLyrics\Lyrics\` have enhanced LRC word tags now:

- `David Ferguson - The Housebuilding Song.lrc`
- `Rocco DeLuca And The Burden - Crash of Worlds.lrc`
- `SS Taker Gaming - Badfinger - Baby Blue (Breaking Bad Soundtrack).lrc`

## 8. How to use a word-timed file in the mod

1. Save the file as `Artist - Song.lrc` in `BepInEx\plugins\LiftoffLyrics\Lyrics\` in the game folder.
2. Each line needs a line time, then one `<mm:ss.xx>` (or `<mm:ss.xxx>`) tag in front of each word, for example `[00:19.76]<00:19.76>When <00:20.11>you <00:20.33>were <00:20.61>here`.
3. Keep a space between words. A tag inside one unbroken word does not start a new word.
4. Play the song. The companion app and F2 timing section show `Timing: word timing` when the line uses the tags.
5. With word timing, the mod places one word at a time at its exact start time.

