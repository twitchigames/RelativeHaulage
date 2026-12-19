Station models go here: one folder per faction, named for the star the faction spawns from (Sol, for example).
A model's file name must match an economy file: farm.glb needs Economies/farm.txt. A model with no matching economy file is never used.
The one exception is shipyard.glb. A shipyard is a station that has a shipyard, whatever its economy, so it has no economy file.
A kind with no model uses that faction's trade model. A faction with no folder borrows another faction's models.
A model can come in levels of detail: hab_LOD0.glb is the most detailed, then hab_LOD1.glb, hab_LOD2.glb. A model with no _LOD suffix is one level used at every distance.
