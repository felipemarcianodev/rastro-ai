using System.Text.Json.Nodes;
using Rastro.Infrastructure.Repositories;

namespace Rastro.Tests.Infrastructure;

public class RepositoryConfigFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "rastro-config-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Fact] // INFRA-CFG-001
    public void Add_DoisRepositorios_GravaOConfigInteiroSemDeixarArquivoTemporario()
    {
        var home = Path.Combine(_folder, "home");
        var repoA = Directory.CreateDirectory(Path.Combine(_folder, "a")).FullName;
        var repoB = Directory.CreateDirectory(Path.Combine(_folder, "b")).FullName;
        var configPath = Path.Combine(home, "config.json");
        var config = new RepositoryConfigFile(configPath);

        config.Add("a", repoA);
        config.Add("b", repoB);

        // A gravação passa por um arquivo ao lado e troca de uma vez: no fim só fica o config.json, válido e completo.
        Assert.Equal(["config.json"], Directory.GetFiles(home).Select(Path.GetFileName));
        Assert.NotNull(JsonNode.Parse(File.ReadAllText(configPath)));
        Assert.Equal(["a", "b"], new RepositoryConfigFile(configPath).List().Select(r => r.Name).Order());
    }

    // No Windows, um arquivo aberto para leitura não pode ser trocado: a API relê o config.json quando ele muda, e
    // dois cadastros seguidos caíam nessa janela. O leitor abre como o provedor de configuração do .NET.
    // No Linux a troca nunca é recusada, e o teste só confere o resultado.
    [Fact] // INFRA-CFG-002
    public void Add_ConfigAbertoPorUmLeitor_EsperaALeituraTerminarEGrava()
    {
        var repo = Directory.CreateDirectory(Path.Combine(_folder, "a")).FullName;
        var other = Directory.CreateDirectory(Path.Combine(_folder, "b")).FullName;
        var configPath = Path.Combine(_folder, "home", "config.json");
        var config = new RepositoryConfigFile(configPath);
        config.Add("a", repo);

        var reader = new FileStream(configPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        // Thread própria, e não Task.Run: com a suíte cheia, o pool atrasa mais que a espera da gravação (1 segundo).
        var release = new Thread(() =>
        {
            Thread.Sleep(200);
            reader.Dispose();
        });
        release.Start();
        var result = config.Add("b", other);
        release.Join();

        Assert.Equal(RepositoryConfigOutcome.Added, result.Outcome);
        Assert.Equal(["a", "b"], config.List().Select(r => r.Name).Order());
        Assert.Equal(["config.json"], Directory.GetFiles(Path.GetDirectoryName(configPath)!).Select(Path.GetFileName));
    }
}
