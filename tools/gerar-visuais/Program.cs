using System.IO;
using System.Windows.Media.Imaging;
using Vitral.Core.Perfis;

/// Desenha as imagens e grava os perfis dos visuais prontos (spec de 01/01/2027 §3 e §4):
///   . tools/env.ps1; dotnet run -c Release --project tools/gerar-visuais -- src/Vitral.App/Visuais [ids]
/// A imagem que vale é a do repositório: rode só para mudar um visual.
static class Program
{
    private const int Largura = 3840, Altura = 2400;

    private sealed record Visual(string Id, string Nome, Modo Modo, string Destaque, AparenciaPerfil Aparencia, FormasPerfil Formas);

    private static AjustesAparencia A(string? fundo = null, int? transparencia = null, string? destaque = null, CantosParte? cantos = null) =>
        new(null, fundo, transparencia, destaque, cantos);

    private static FormasPerfil F(FormatoDoca doca, TamanhoIcones icones, FormatoNotch notch, TamanhoNotch tamanho, DisposicaoIlhas ilhas,
        DistanciaIlhas distancia = DistanciaIlhas.ComRespiro, CorIconesDoca cor = CorIconesDoca.Originais) =>
        new(new(doca, icones, null, cor), new(notch, tamanho), new(ilhas, distancia));

    private static readonly Visual[] Visuais =
    [
        new("aurora", "Aurora", Modo.Escuro, "#1E8C78",
            new(TemaAparencia.VidroEscuro, A("#071A26", 32, "#4FE3B4"), Notch: A("#030A10")),
            F(FormatoDoca.Flutuante, TamanhoIcones.Medio, FormatoNotch.Encaixado, TamanhoNotch.Normal, DisposicaoIlhas.Separadas)),
        new("onix", "Ônix", Modo.Escuro, "#5A5D66",
            new(TemaAparencia.PretoSolido, A(destaque: "#E8E8EC", cantos: CantosParte.Suaves)),
            F(FormatoDoca.Flutuante, TamanhoIcones.Pequeno, FormatoNotch.Encaixado, TamanhoNotch.Compacto, DisposicaoIlhas.SemFundo, cor: CorIconesDoca.PretoEBranco)),
        new("rosacea", "Rosácea", Modo.Escuro, "#8A4BC8",
            new(TemaAparencia.VidroEscuro, A("#1D0F38", 24, "#FFC04D"), Notch: A("#0B0A10")),
            F(FormatoDoca.Flutuante, TamanhoIcones.Grande, FormatoNotch.Ilha, TamanhoNotch.Normal, DisposicaoIlhas.Separadas)),
        new("neblina", "Neblina", Modo.Claro, "#3F7480",
            new(TemaAparencia.Claro, A("#F3F7F7", 12, "#235A66"), Notch: A("#F3F7F7")),
            F(FormatoDoca.Corrida, TamanhoIcones.Medio, FormatoNotch.SemOrelhas, TamanhoNotch.Normal, DisposicaoIlhas.BarraUnica, DistanciaIlhas.Encostadas)),
        new("mare", "Maré", Modo.Claro, "#0E8C9E",
            new(TemaAparencia.Claro, A("#FFFFFF", 13, "#075F6E"), Notch: A("#FFFFFF")),
            F(FormatoDoca.Flutuante, TamanhoIcones.Grande, FormatoNotch.Ilha, TamanhoNotch.Grande, DisposicaoIlhas.Separadas)),
        new("dunas", "Dunas", Modo.Claro, "#C2603F",
            new(TemaAparencia.Claro, A("#FFF6EA", 12, "#963C22"), Notch: A("#3A1C14", destaque: "#FFB48A")),
            F(FormatoDoca.Flutuante, TamanhoIcones.Medio, FormatoNotch.Encaixado, TamanhoNotch.Normal, DisposicaoIlhas.Separadas)),
    ];

    private static void Main(string[] args)
    {
        var repo = new RepositorioPerfis(args[0]);
        foreach (var v in Visuais.Where(v => args.Length == 1 || args.Contains(v.Id)))
        {
            string tmp = Path.GetTempFileName();
            try
            {
                var jpg = new JpegBitmapEncoder { QualityLevel = 90 };
                jpg.Frames.Add(BitmapFrame.Create(Arte.Render(Arte.Todas.Single(a => a.Nome == v.Id).Cor, Largura, Altura, 2)));
                using (var s = File.Create(tmp)) jpg.Save(s);
                // A pasta leva o id, sem acento; o nome do perfil fica dentro do arquivo.
                string imagem = repo.GuardarImagem(v.Id, tmp);
                var perfil = new Perfil(PerfilJson.EsquemaSuportado, v.Nome, null,
                    new AjustesNativosPerfil(v.Modo, v.Modo, v.Destaque, null, null, null, null, null),
                    Aparencia: v.Aparencia, Formas: v.Formas, Papel: new PapelPerfil(imagem, null, AjustePapel.Preencher));
                File.WriteAllText(Path.Combine(args[0], v.Id, "perfil.json"), PerfilJson.Escrever(perfil) + "\n");
                foreach (var velha in Directory.GetFiles(Path.Combine(args[0], v.Id, "papel")).Where(f => Path.GetFileName(f) != imagem)) File.Delete(velha);
                Console.WriteLine($"{v.Nome}: {imagem}, {new FileInfo(tmp).Length / 1024} KB");
            }
            finally { File.Delete(tmp); }
        }
    }
}
