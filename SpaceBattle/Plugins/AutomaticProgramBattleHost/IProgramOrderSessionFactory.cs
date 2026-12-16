using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public interface IProgramOrderSessionFactory
{
    IProgramOrderSession Open(IPlayerProgramStore programs);
}
