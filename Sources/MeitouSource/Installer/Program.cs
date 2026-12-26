// Standalone build and installation example for the MeitouSource package. GPL-3.0-or-later.
// Operates on a separate test directory. Does not install game files or launch any game.
using System;
using System.IO;
using Viewer;

if (args.Length != 2 || args[0].Length == 0 || !Path.IsPathFullyQualified(args[0]))
    throw new ArgumentException("Supply an absolute empty staging directory and the absolute official ZIP path.");
var stage = MeitouClient.LocalPath(args[0]);
if (Directory.GetFileSystemEntries(stage).Length != 0)
    throw new InvalidDataException("Staging directory must be empty.");
await MeitouClient.InstallAsync(stage, args[1], new Progress<string>(Console.WriteLine), default);
Console.WriteLine("Installed and verified the client in " + Path.Combine(stage,"Play"));
