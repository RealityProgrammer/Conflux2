using TUnit.AspNetCore;

namespace Conflux.IntegrationTests.Infrastructure;

internal abstract class TestsBase : WebApplicationTest<WebApplicationFactory, Program>;