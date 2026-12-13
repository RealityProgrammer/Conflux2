using MemoryPack;

namespace Conflux.WebApi.Dto;

[MemoryPackable]
public sealed partial record IdempotentResponse(string JsonBody, int StatusCode);