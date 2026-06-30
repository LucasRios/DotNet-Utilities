using PuppeteerSharp;  // Biblioteca para automação de navegação em browsers (usando Chromium)
using System;           // Namespace para funcionalidades básicas do .NET, como Console e Exceptions
using System.Collections.Generic;  // Biblioteca para coleções genéricas como Listas e Dicionários
using System.IO;        // Biblioteca para operações de leitura e escrita de arquivos
using System.Linq;      // Biblioteca que fornece LINQ para manipulação de dados
using System.Text;      // Biblioteca para codificação de strings
using System.Threading.Tasks;  // Biblioteca para trabalhar com tarefas assíncronas (async/await)

namespace GerarPDF  // Nome do namespace, usado para agrupar o código
{
    class Program  // Classe principal que contém o ponto de entrada do aplicativo
    {
        static void Main(string[] args)  // Método principal que é executado ao iniciar o programa
        {
            // Inicializa as variáveis que vão armazenar os caminhos dos arquivos
            string arquivo = "";   // Caminho do arquivo de entrada (html ou conteúdo a ser convertido)
            string saveas = "";    // Caminho de saída onde o arquivo PDF será salvo

            // Verifica se argumentos foram passados para o programa ao iniciar
            if (args.Length != 0)
            {
                arquivo = args[0];  // Se o primeiro argumento existir, atribui o caminho do arquivo
            }
            if (args.Length > 1)
            {
                saveas = args[1];   // Se o segundo argumento existir, atribui o caminho para salvar o PDF
            }

            // Exibe os caminhos passados como argumentos e o diretório atual no console
            Console.WriteLine(arquivo);
            Console.WriteLine(saveas);
            Console.WriteLine(Directory.GetCurrentDirectory());

            // Lê o conteúdo do arquivo passado como argumento, usando a codificação padrão
            arquivo = File.ReadAllText(arquivo, Encoding.Default);

            // Exibe o conteúdo do arquivo lido no console (para depuração)
            Console.WriteLine(arquivo);

            // Chama a função assíncrona para gerar o PDF, aguardando sua execução com GetAwaiter().GetResult()
            gerarPDFAsync(arquivo, saveas).GetAwaiter().GetResult();
            // Console.ReadKey(); // Comentado, caso o código precise ser pausado após a execução
        }

        // Função assíncrona que converte o conteúdo de um arquivo HTML (ou similar) em PDF
        static async Task gerarPDFAsync(string arquivo_origem, string saveas)
        {
            try
            {
                // Instancia o 'browserFetcher', que é responsável por baixar e manter a versão correta do Chromium
                var browserFetcher = new BrowserFetcher(new BrowserFetcherOptions
                {
                    // Define o caminho onde o Chromium será baixado e armazenado
                    Path = Directory.GetCurrentDirectory() + @"\GerarPDF"
                });

                // A linha abaixo está comentada, mas seria responsável por baixar o Chromium caso não esteja presente
                // await browserFetcher.DownloadAsync(BrowserFetcher.DefaultChromiumRevision);

                // Lança o navegador (Chromium) de forma assíncrona, em modo headless (sem interface gráfica)
                var browser = await Puppeteer.LaunchAsync(
                    new LaunchOptions
                    {
                        Headless = true,  // Executa o Chromium sem interface gráfica
                        // Define o caminho do Chromium a ser usado
                        ExecutablePath = browserFetcher.RevisionInfo(BrowserFetcher.DefaultChromiumRevision).ExecutablePath
                    });

                try
                {
                    // Cria uma nova página (abas do navegador)
                    var page = await browser.NewPageAsync();
                    // Define o conteúdo HTML da página com o conteúdo do arquivo de origem
                    await page.SetContentAsync(arquivo_origem);
                    // Espera 10 segundos para garantir que o conteúdo foi completamente carregado
                    await page.WaitForTimeoutAsync(10000);
                    // Converte a página carregada para PDF e salva no caminho especificado
                    await page.PdfAsync(saveas + ".pdf");

                }
                catch (Exception e)
                {
                    // Erro durante a renderização da página ou geração do PDF
                    Console.WriteLine("Erro ao gerar PDF: " + e.Message);
                }
                finally
                {
                    // Fecha o navegador após a execução (independente de erro ou não)
                    await browser.CloseAsync();
                }
            }
            catch (Exception e)
            {
                // Erro ao inicializar o Chromium ou durante a execução da tarefa principal
                Console.WriteLine("Erro ao inicializar o navegador: " + e.Message);
            }
        }

    }
}
