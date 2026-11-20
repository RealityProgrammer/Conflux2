using TUnit.AspNetCore;

namespace Conflux.IntegrationTests.Infrastructure;

public abstract class IntegrationTestsBase : WebApplicationTest<WebApplicationFactory, Program>;