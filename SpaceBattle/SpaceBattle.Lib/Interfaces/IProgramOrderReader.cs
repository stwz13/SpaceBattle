namespace SpaceBattle.Lib;

public interface IProgramOrderReader
{
    ProgramOrder? Read(string output, IPlayerProgramLimits limits);
}
