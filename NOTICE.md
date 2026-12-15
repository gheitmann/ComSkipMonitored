# NOTICE

ComSkip Monitored for MediaPortal 1.39 is a clean-room rebuild of the MediaPortal
TV Server plugin "ComSkip Monitored" by johns11 (19 August 2013; no version
number in the MediaPortal Extensions repository), whose source code is not
publicly available.

- Original repository entry: MediaPortal Extensions, "Plugins / Other / ComSkip
  Monitored", version "(none)", johns11
- Forum thread: https://forum.team-mediaportal.com/threads/comskipmonitored-tvserver-plugin.107127

This rebuild contains no code of the original; it re-implements the idea
(monitoring TV Server recordings and running Comskip on newly finished ones)
with the MediaPortal 1.39 TV Server plugin interfaces (`ITvServerPlugin`,
`ITvServerEvent`, `SetupTv.SectionSettings`, `TvDatabase.Recording`,
`TvDatabase.TvBusinessLayer`).

Comskip itself (https://www.comskip.org/) is a separate program by Erik
Tilley / Comskip authors and is not included; the plugin only starts a
configured `comskip.exe`.

No licence restrictions apply to this rebuild; MediaPortal is a trademark of
its respective owners. This rebuild is not affiliated with or endorsed by the
MediaPortal team.
