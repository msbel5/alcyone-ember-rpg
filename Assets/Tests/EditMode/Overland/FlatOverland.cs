using EmberCrpg.Domain.Overland;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.Worldgen;

namespace EmberCrpg.Tests.EditMode.Overland
{
    /// <summary>
    /// Builds a small overland map from the flat worldgen path. Test-only on purpose (B28): the game
    /// projects the planet pipeline, which gives a different map for the same seed.
    /// </summary>
    internal static class FlatOverland
    {
        public static OverlandMap Generate(uint seed, OverlandParameters parameters)
        {
            return OverlandWorldgen.Generate(WorldgenService.Generate(seed, WorldgenParameters.Default), parameters);
        }
    }
}
