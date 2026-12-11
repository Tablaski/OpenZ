# Superseded AI Maps

This archive holds earlier campaign conversions superseded by a rebalanced
variant or an official OpenZ map. The original native layouts of Just Deserts
and Frostbite are included with their decoded grids. Those two originals had
no converted scene. Unity skips this directory.

`catalog.json` records the preferred replacement and file checksums for each
archived map. The stored paths are relative to the AI Maps package. To restore
a map, return its assets to those paths, restore its catalog entry, regenerate
the C# catalog and enable the scene in Unity. Preserve the map ID and Unity
metadata when restoring a layout for an older recording.
