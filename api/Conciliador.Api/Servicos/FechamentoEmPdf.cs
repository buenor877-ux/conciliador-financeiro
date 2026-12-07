using System.Globalization;
using Conciliador.Api.Contratos;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Conciliador.Api.Servicos;

/// <summary>
/// O fechamento em PDF, desenhado com o QuestPDF. É o resumo para ler e arquivar:
/// totais, contas, categorias e o que ficou pendente. Todas as linhas estão no Excel.
/// </summary>
public static class FechamentoEmPdf
{
    /// <summary>Cada lista do PDF para aqui, para um mês enorme não virar centenas de páginas.</summary>
    public const int LinhasPorLista = 500;

    // A imagem roda sem pacotes de cultura (InvariantGlobalization): o formato brasileiro é montado à mão.
    private static readonly NumberFormatInfo Reais = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = ".",
    };

    private static readonly string[] Meses =
    [
        "janeiro", "fevereiro", "março", "abril", "maio", "junho",
        "julho", "agosto", "setembro", "outubro", "novembro", "dezembro",
    ];

    public static string Dinheiro(decimal valor) => "R$ " + valor.ToString("N2", Reais);

    public static string NomeDoMes(string mes) =>
        ServicoDeFechamento.TentarLerMes(mes, out var data) ? $"{Meses[data.Month - 1]} de {data.Year}" : mes;

    public static byte[] Gerar(Fechamento f) => Document.Create(documento => documento.Page(pagina =>
    {
        pagina.Size(PageSizes.A4);
        pagina.Margin(36);
        pagina.DefaultTextStyle(estilo => estilo.FontSize(9));

        pagina.Header().PaddingBottom(10).Column(coluna =>
        {
            coluna.Item().Text($"Fechamento de {NomeDoMes(f.Mes)}").FontSize(18).Bold();
            coluna.Item().Text($"{f.Empresa} · CNPJ {f.Cnpj}").FontSize(11);
            coluna.Item().Text($"Gerado em {f.GeradoEm} (horário de Brasília)").FontColor(Colors.Grey.Darken1);
        });

        pagina.Content().Column(coluna =>
        {
            coluna.Spacing(14);
            Resumo(coluna, f.Resumo);

            Tabela(coluna, "Por conta", f.Contas,
                [("Conta", 4, false), ("Linhas", 1, true), ("Entradas", 2, true), ("Saídas", 2, true), ("Sem par", 1, true)],
                c => [c.Conta, Numero(c.Linhas), Dinheiro(c.Entradas), Dinheiro(c.Saidas), Numero(c.SemPar)]);

            Tabela(coluna, "Por categoria", f.Categorias,
                [("Categoria", 4, false), ("Linhas", 1, true), ("Entradas", 2, true), ("Saídas", 2, true), ("Sugeridas", 1, true)],
                c => [c.Categoria, Numero(c.Linhas), Dinheiro(c.Entradas), Dinheiro(c.Saidas), Numero(c.Sugeridas)]);

            Tabela(coluna, "No extrato, sem par no financeiro",
                f.Movimentos.Where(m => m.Situacao == ServicoDeFechamento.SemPar).ToList(),
                [("Data", 2, false), ("Conta", 3, false), ("Descrição", 5, false), ("Valor", 2, true)],
                m => [Dia(m.Data), m.Conta, m.Descricao, Dinheiro(m.Valor)]);

            Tabela(coluna, "No financeiro, sem par no extrato", f.LancamentosSemPar,
                [("Data", 2, false), ("Conta", 3, false), ("Descrição", 5, false), ("Valor", 2, true)],
                l => [Dia(l.Data), l.Conta, l.Descricao, Dinheiro(l.Valor)]);

            Tabela(coluna, "Duplicidades e valores divergentes", f.Alertas,
                [("Tipo", 2, false), ("Data", 2, false), ("Descrição", 6, false), ("Valor", 2, true)],
                a => [a.Tipo, Dia(a.Data), a.Descricao, Dinheiro(a.Valor)]);
        });

        pagina.Footer().AlignRight().Text(texto =>
        {
            texto.Span("Página ");
            texto.CurrentPageNumber();
            texto.Span(" de ");
            texto.TotalPages();
        });
    })).GeneratePdf();

    private static void Resumo(ColumnDescriptor coluna, TotaisDoMes r) => Tabela(
        coluna,
        "Resumo",
        new (string Nome, string Valor)[]
        {
            ("Linhas no extrato", Numero(r.Linhas)),
            ("Entradas", Dinheiro(r.Entradas)),
            ("Saídas", Dinheiro(r.Saidas)),
            ("Resultado do mês", Dinheiro(r.Resultado)),
            ("Conciliadas", Numero(r.Conciliadas)),
            ("A confirmar", Numero(r.AConfirmar)),
            ("Sem par no extrato", Numero(r.SemParExtrato)),
            ("Sem par no financeiro", Numero(r.SemParLancamentos)),
            ("Duplicidades e divergências", Numero(r.Alertas)),
        },
        [("Item", 3, false), ("Valor", 2, true)],
        linha => [linha.Nome, linha.Valor]);

    private static void Tabela<T>(
        ColumnDescriptor coluna,
        string titulo,
        IReadOnlyList<T> linhas,
        (string Nome, float Largura, bool Direita)[] colunas,
        Func<T, string[]> celulas) => coluna.Item().Column(secao =>
    {
        secao.Item().PaddingBottom(4).Text(titulo).FontSize(12).Bold();
        if (linhas.Count == 0)
        {
            secao.Item().Text("Nada neste mês.").FontColor(Colors.Grey.Darken1);
            return;
        }

        secao.Item().Table(tabela =>
        {
            tabela.ColumnsDefinition(definicao =>
            {
                foreach (var c in colunas)
                {
                    definicao.RelativeColumn(c.Largura);
                }
            });

            // O cabeçalho se repete quando a tabela passa para outra página.
            tabela.Header(cabecalho =>
            {
                foreach (var c in colunas)
                {
                    Celula(cabecalho.Cell(), c.Direita).Text(c.Nome).Bold();
                }
            });

            foreach (var linha in linhas.Take(LinhasPorLista))
            {
                var valores = celulas(linha);
                for (var i = 0; i < colunas.Length; i++)
                {
                    Celula(tabela.Cell(), colunas[i].Direita).Text(valores[i]);
                }
            }
        });

        if (linhas.Count > LinhasPorLista)
        {
            secao.Item().PaddingTop(4)
                .Text($"E mais {Numero(linhas.Count - LinhasPorLista)} linhas. A lista completa está no Excel.")
                .Italic();
        }
    });

    private static IContainer Celula(IContainer celula, bool direita)
    {
        var pronta = celula.BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(2).PaddingHorizontal(3);
        return direita ? pronta.AlignRight() : pronta;
    }

    private static string Numero(int valor) => valor.ToString("N0", Reais);

    private static string Dia(DateOnly dia) => dia.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}
