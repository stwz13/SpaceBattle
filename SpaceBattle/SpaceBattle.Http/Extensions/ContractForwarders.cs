using System.Runtime.CompilerServices;
using SpaceBattle.Http;

[assembly: TypeForwardedTo(typeof(IHttpHostModule))]
[assembly: TypeForwardedTo(typeof(IHttpRouteModule))]
[assembly: TypeForwardedTo(typeof(SharedServices))]
[assembly: TypeForwardedTo(typeof(IHttpGameProjectionFallback))]
[assembly: TypeForwardedTo(typeof(IHttpProgramSubmission))]
[assembly: TypeForwardedTo(typeof(IHttpProgramOrderSubmission))]
[assembly: TypeForwardedTo(typeof(PlayerRequestAuthentication))]
