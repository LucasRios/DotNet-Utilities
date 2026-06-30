// Importação de namespaces necessários
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace BuscaPalavrasEmArquivos
{
    class Program
    {
        static void Main()
        {
            // -----------------------------------------------------------------------
            // CONFIGURAÇÃO: ajuste estes dois caminhos antes de executar o programa.
            // -----------------------------------------------------------------------

            // Caminho da pasta raiz onde os arquivos serão pesquisados recursivamente.
            // Exemplo: @"C:\MeusProjetos\VisualStudio" ou @"D:\Fontes"
            string pastaDestino = @"CAMINHO_DA_PASTA_A_PESQUISAR";

            // Caminho para o arquivo .txt que contém as palavras a serem buscadas,
            // uma palavra por linha. Exemplo: @"C:\palavras.txt"
            string caminhoPalavras = @"CAMINHO_DO_ARQUIVO_DE_PALAVRAS\palavras.txt";

            // -----------------------------------------------------------------------

            // Valida se a pasta de destino existe antes de iniciar a busca
            if (!Directory.Exists(pastaDestino))
            {
                Console.WriteLine("A pasta não existe. Verifique o caminho em 'pastaDestino'.");
                return;
            }

            // Valida se o arquivo de palavras existe antes de tentar lê-lo
            if (!File.Exists(caminhoPalavras))
            {
                Console.WriteLine("Arquivo de palavras não encontrado. Verifique o caminho em 'caminhoPalavras'.");
                return;
            }

            // Lê todas as palavras do arquivo, ignorando linhas em branco e removendo duplicatas
            // Armazena em um HashSet para garantir performance nas buscas e evitar duplicações
            HashSet<string> palavras = new HashSet<string>(
                File.ReadAllLines(caminhoPalavras) // Lê todas as linhas do arquivo
                    .Where(l => !string.IsNullOrWhiteSpace(l)) // Ignora linhas vazias
                    .Select(p => p.Trim()), // Remove espaços em branco no início/fim de cada linha
                StringComparer.OrdinalIgnoreCase // Compara palavras ignorando maiúsculas/minúsculas
            );

            // Busca todos os arquivos na pasta e subpastas
            List<string> arquivos = Directory.GetFiles(pastaDestino, "*.*", SearchOption.AllDirectories).ToList();

            // Lista que armazenará os resultados das buscas para exportar depois
            List<string> resultados = new List<string>();

            // Armazena as palavras que foram encontradas pelo menos uma vez em qualquer arquivo
            HashSet<string> palavrasEncontradas = new HashSet<string>();

            int i = 0; // Contador para exibir progresso da busca
            foreach (var arquivo in arquivos)
            {
                try
                {
                    // Lê todo o conteúdo do arquivo atual
                    string conteudo = File.ReadAllText(arquivo);
                    bool encontrouAlgo = false; // Flag para indicar se alguma palavra foi encontrada neste arquivo

                    Console.WriteLine($"procurando em arquivo {i.ToString()}  de {arquivos.Count().ToString()}");
                    i++;

                    // Para cada palavra do conjunto, verifica se ela está presente no conteúdo do arquivo
                    foreach (var palavra in palavras)
                    {
                        // Usa IndexOf com comparação que ignora maiúsculas/minúsculas
                        if (conteudo.IndexOf(palavra, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            // Adiciona no resultado a palavra encontrada e o nome do arquivo
                            resultados.Add($"{palavra};{arquivo}");
                            palavrasEncontradas.Add(palavra); // Marca a palavra como encontrada
                            encontrouAlgo = true; // Atualiza a flag para este arquivo
                        }
                    }

                    // Se nenhuma palavra foi encontrada no arquivo, adiciona uma linha no resultado
                    if (!encontrouAlgo)
                    {
                        resultados.Add($"Nenhuma palavra encontrada;{arquivo}");
                    }
                }
                catch (Exception ex)
                {
                    // Trata exceções de leitura de arquivos, como arquivos corrompidos ou inacessíveis
                    Console.WriteLine($"Erro ao ler o arquivo {arquivo}: {ex.Message}");
                }
            }

            // Identifica palavras que não foram encontradas em nenhum arquivo
            // e adiciona essa informação ao resultado
            foreach (var palavra in palavras.Except(palavrasEncontradas))
            {
                resultados.Add($"{palavra};nenhum arquivo encontrado");
            }

            // Define o caminho do arquivo CSV de saída onde os resultados serão salvos
            string caminhoCsv = Path.Combine(pastaDestino, "resultado_resultado_bd_padrao.csv");

            // Escreve todas as linhas de resultado no arquivo
            File.WriteAllLines(caminhoCsv, resultados);

            // Mensagem final informando onde os resultados foram salvos
            Console.WriteLine($"Busca concluída! O resultado foi salvo em: {caminhoCsv}");

            // Aguarda o usuário pressionar uma tecla antes de encerrar
            Console.ReadKey();
        }
    }
}
