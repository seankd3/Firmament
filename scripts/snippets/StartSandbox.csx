        string name = "@A0@";
        if (HighLogic.LoadedScene != GameScenes.MAINMENU)
        {
            throw new InvalidOperationException("StartSandbox needs the main menu, but the game is in " + HighLogic.LoadedScene);
        }

        var menu = Object.FindObjectOfType<MainMenu>();
        if (menu == null)
        {
            throw new InvalidOperationException("the main menu scene has no MainMenu");
        }

        MainMenu.pName = KSPUtil.SanitizeString(name, '_', true);
        if (MainMenu.newGameMode != Game.Modes.SANDBOX || MainMenu.newGameParameters == null)
        {
            MainMenu.newGameMode = Game.Modes.SANDBOX;
            MainMenu.newGameParameters = GameParameters.GetDefaultParameters(Game.Modes.SANDBOX, GameParameters.Preset.Normal);
        }

        menu.NewGame();
        if (System.IO.Directory.Exists(KSPUtil.ApplicationRootPath + "saves/" + MainMenu.pName))
        {
            menu.OverWriteNewGame();
        }
        else
        {
            menu.ConfirmNewGame();
        }

        await Wait.Scene(GameScenes.SPACECENTER);

        // Every new game, sandbox included, gets stock's intro tutorial: a greeting at the space center now, and in
        // the editors and the tracking station later, each with an input lock. This finishes it as its own setup does
        // once all three greetings are answered, so that no later scene opens one.
        HighLogic.CurrentGame.RemoveProtoScenarioModule(typeof(ScenarioNewGameIntro));
        foreach (var intro in Object.FindObjectsOfType<ScenarioNewGameIntro>())
        {
            intro.kscComplete = true;
            intro.editorComplete = true;
            intro.tsComplete = true;
            intro.CloseTutorialWindow();
        }

        GamePersistence.SaveGame("persistent", HighLogic.SaveFolder, SaveMode.OVERWRITE);
        await Wait.Until(() => Object.FindObjectsOfType<ScenarioNewGameIntro>().Length == 0);