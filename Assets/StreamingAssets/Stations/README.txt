Station models go here: one folder per faction, named for the star the faction spawns from (Sol, for example).
A model's file name must match an economy file: farm.glb needs Economies/farm.txt. A model with no matching economy file is never used.
Shipyards have an economy file too (shipyard.txt), so shipyard.glb is a model like any other.
A kind with no model uses that faction's trade model. A faction with no folder borrows another faction's models.
A model can come in levels of detail: hab_LOD0.glb is the most detailed, then hab_LOD1.glb, hab_LOD2.glb. A model with no _LOD suffix is one level used at every distance.
A part turns by itself when its name starts with ROT_ and the letter of its own axis: ROT_Y_ring turns about its Y axis, as the file has it. It turns so that its rim feels Earth's gravity, but never faster than once in ten real seconds. Its size is read in metres, so make the file in metres. Name its pieces after it, such as ROT_Y_ring_glass, so they keep up with it, whether they hang on it or stand beside it. A number makes a part of its own: ROT_Z_drill_2 is a second drill.
