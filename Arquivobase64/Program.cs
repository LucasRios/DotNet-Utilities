using System;
using System.IO;

namespace Arquivobase64
{
    internal class Program
    {
        static void Main()
        {
            // Caminho do arquivo a ser convertido em Base64. Altere para o caminho do seu arquivo.
            string filePath = @"Diretório do Arquivo";

            // Chama a função que converte o arquivo em Base64
            string base64String = ConvertFileToBase64(filePath);

            // Salva a string Base64 gerada em um arquivo de texto
            // O arquivo "arquivo_base64.txt" será criado no diretório atual
            File.WriteAllText("arquivo_base64.txt", base64String);
        }

        // Função que converte o conteúdo de um arquivo para uma string Base64
        static string ConvertFileToBase64(string filePath)
        {
            // Verifica se o arquivo existe no caminho fornecido
            if (!File.Exists(filePath))
            {
                // Se o arquivo não for encontrado, lança uma exceção informando o erro
                throw new FileNotFoundException("Arquivo não encontrado.", filePath);
            }

            // Lê todos os bytes do arquivo (conteúdo do arquivo binário)
            byte[] fileBytes = File.ReadAllBytes(filePath);

            // Converte os bytes do arquivo em uma string codificada em Base64
            string base64Data = Convert.ToBase64String(fileBytes);

            // Obtém o tipo MIME do arquivo com base na sua extensão
            string mimeType = GetMimeType(filePath);

            // Retorna a string Base64 no formato apropriado para ser usada em um URI de dados
            // A string final é: data:{tipo MIME};base64,{dados Base64 do arquivo}
            return $"data:{mimeType};base64,{base64Data}";
        }

        // Função que determina o tipo MIME do arquivo com base em sua extensão
        static string GetMimeType(string filePath)
        {
            // Obtém a extensão do arquivo (por exemplo, .pdf, .jpg, .png)
            string extension = Path.GetExtension(filePath).ToLower();

            // Verifica a extensão do arquivo e retorna o tipo MIME correspondente
            if (extension == ".txt") return "text/plain";    // Arquivo de texto
            if (extension == ".jpg") return "image/jpeg";    // Imagem JPEG
            if (extension == ".png") return "image/png";     // Imagem PNG
            if (extension == ".pdf") return "application/pdf"; // Arquivo PDF
            if (extension == ".html") return "text/html";    // Arquivo HTML
            if (extension == ".csv") return "text/csv";      // Arquivo CSV

            // Se a extensão não for uma das anteriores, retorna um tipo MIME genérico
            return "application/octet-stream"; // Tipo genérico para arquivos desconhecidos
        }
    }
}
