Station models go here: one folder per faction, named for the star the faction spawns from (Sol, for example).
A model's file name must match an economy file: farm.glb needs Economies/farm.txt. A model with no matching economy file is never used.
Shipyards have an economy file too (shipyard.txt), so shipyard.glb is a model like any other.
A kind with no model uses that faction's trade model. A faction with no folder borrows another faction's models.
A model can come in levels of detail: hab_LOD0.glb is the most detailed, then hab_LOD1.glb, hab_LOD2.glb. A model with no _LOD suffix is one level used at every distance.
