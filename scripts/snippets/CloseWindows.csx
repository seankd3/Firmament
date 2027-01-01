int n = 0; foreach (var v in FlightGlobals.Vessels.ToArray()) if (v != FlightGlobals.ActiveVessel && v.vesselType != VesselType.SpaceObject) { v.Die(); n++; } return "cleared " + n;
