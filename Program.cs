using var game = new Runner_Game.Game1();
try { game.Run(); }
catch (System.Exception e) when (!System.Diagnostics.Debugger.IsAttached)  // in Visual Studio it breaks like normal instead
{
    // Crashed: leave crash.txt next to the game so a player can send it in, then go down like normal
    try { System.IO.File.WriteAllText(System.IO.Path.Combine(System.AppContext.BaseDirectory, "crash.txt"), $"Rock Rush v{Runner_Game.Game1.Version}  {System.DateTime.Now}\n\n{e}"); } catch { }
    throw;
}
