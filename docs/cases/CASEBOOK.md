# Ceobe’s Bento · Replay evidence

Thank you to the players who made their runs available for review. Examples describe particular runs. A pick frequency does not establish that an operator is optimal.

| Topic | Where to look | What is included |
| --- | --- | --- |
| Sami | data/sami/year-study.json | 480 node observations, including 465 marked as checked, 663 same-floor sightings and 2,038 recruitment or promotion events |
| Sami boss preparation | Pre-battle picks | 29 of the 45 encounters have same-run evidence, with 487 links to earlier choices |
| Sarkaz | data/sarkaz/replays.json | 172 parts, 2,435 picks or promotions, 996 decisions and 853 encounters. Try searching for 极境 in the replay library |

The source ZIP keeps these files under Desktop. Place check_casebook.py next to reference.json and run Python 3 with the path to an original ZIP.

~~~text
python check_casebook.py "<path-to-zip>"
~~~

The offline checker reads the archive digest, 25 required files and the case counts without extracting or executing the software. Use a trusted reference file. A matching digest does not establish safety or accuracy.

For corrections, share the version, theme, stage, public video ID, part, timestamp and what was visible before the choice. Add the reveal timestamp separately. Remove account identifiers, private records and credentials. Reports submitted to the [issue tracker](https://github.com/Rhitta122/Ceobe-Bento-Feedback/issues) are public.

Old holdout labels record historical splits. All distributed examples are retired from blind evaluation. They support walkthroughs and regression checks. New evaluation material stays outside the distribution. Do not infer a new accuracy estimate from a regression pass.

Project-owned code is licensed under AGPL-3.0-only. Artwork, game text and source videos remain subject to their respective rights. Refer to PROVENANCE.md for sources and credits.
