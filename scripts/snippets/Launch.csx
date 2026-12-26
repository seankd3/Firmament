        string craft = "@A0@";
        string site = "@A1@";
        if (HighLogic.CurrentGame == null)
        {
            throw new InvalidOperationException("Launch needs a game; start or load one first");
        }

        string root = KSPUtil.ApplicationRootPath;
        var candidates = new List<string>();
        if (craft.EndsWith(".craft", StringComparison.OrdinalIgnoreCase))
        {
            candidates.Add(System.IO.Path.IsPathRooted(craft) ? craft : System.IO.Path.Combine(root, craft));
        }
        else
        {
            var facilities = site == "Runway" ? new[] { "SPH", "VAB" } : new[] { "VAB", "SPH" };
            foreach (var facility in facilities)
            {
                candidates.Add(System.IO.Path.Combine(root, "saves", HighLogic.SaveFolder, "Ships", facility, craft + ".craft"));
                candidates.Add(System.IO.Path.Combine(root, "Ships", facility, craft + ".craft"));
            }
        }

        string path = candidates.FirstOrDefault(System.IO.File.Exists);
        if (path == null)
        {
            throw new System.IO.FileNotFoundException("craft not found; looked for " + string.Join(", ", candidates));
        }

        var crew = HighLogic.CurrentGame.CrewRoster.DefaultCrewForVessel(ConfigNode.Load(path));
        FlightDriver.StartWithNewLaunch(path, HighLogic.CurrentGame.flagURL, site, crew);

        // A craft the game cannot load sends the flight scene straight back to the space center, with a dialog.
        GameScenes left = GameScenes.FLIGHT;
        await Wait.Until(() =>
        {
            if (HighLogic.LoadedScene != GameScenes.FLIGHT)
            {
                left = HighLogic.LoadedScene;
                return true;
            }

            // The flight scene is ready before physics starts; staging a vessel that is still packed does nothing.
            return FlightGlobals.ready && FlightGlobals.ActiveVessel != null && !FlightGlobals.ActiveVessel.packed;
        });

        if (left != GameScenes.FLIGHT)
        {
            string dialogs = string.Join("; ", Dialogs.Open.Select(d => d.Title + ": " + d.Message));
            throw new InvalidOperationException("the flight did not start; the game went to " + left + " instead"
                + (dialogs.Length > 0 ? " and shows " + dialogs : "") + " (" + path + ")");
        }

        await Wait.Scene(GameScenes.FLIGHT);