namespace Platform.Contracts;

public interface IRecoveryAccess
{
    IInstanceRecovery Recovery(SharedRequest target);
}
