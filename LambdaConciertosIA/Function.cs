using Amazon.Lambda.APIGatewayEvents;
using Amazon.Lambda.Core;
using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;
using OpenAI;
using OpenAI.Chat;
using System.ClientModel;
using System.Text.Json;

[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.SystemTextJson.DefaultLambdaJsonSerializer))]

namespace LambdaConciertosIA
{
    public class PreguntaRequest
    {
        public string Pregunta { get; set; }
    }

    public class Function
    {
        public async Task<APIGatewayProxyResponse> FunctionHandler(APIGatewayProxyRequest request, ILambdaContext context)
        {
            try
            {
                // 1. Extraer la pregunta del body que viene del API Gateway
                string pregunta = "";
                if (!string.IsNullOrEmpty(request.Body))
                {
                    // Deserializamos tolerando mayúsculas/minúsculas
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    var bodyObj = JsonSerializer.Deserialize<PreguntaRequest>(request.Body, options);
                    pregunta = bodyObj?.Pregunta ?? "Dime algo";
                }

                // 2. Recuperar el secreto de AWS
                string secretName = "PacoOpenAISecrets";
                string region = "us-east-1";
                IAmazonSecretsManager clientSecrets = new AmazonSecretsManagerClient(Amazon.RegionEndpoint.GetBySystemName(region));
                GetSecretValueResponse responseSecrets = await clientSecrets.GetSecretValueAsync(new GetSecretValueRequest { SecretId = secretName });

                var secrets = JsonSerializer.Deserialize<Dictionary<string, string>>(responseSecrets.SecretString);
                string apiKey = secrets["ApiKey"];
                string endpoint = secrets["Endpoint"];

                // 3. Llamar a OpenAI
                ChatClient client = new(
                    credential: new ApiKeyCredential(apiKey),
                    model: "gpt-4.1",
                    options: new OpenAIClientOptions() { Endpoint = new Uri(endpoint) });

                ChatCompletion completion = await client.CompleteChatAsync([
                     new SystemChatMessage("Eres un experto musical que asiste en una aplicación de conciertos. Responde de forma útil y concisa."),
                     new UserChatMessage(pregunta)
                ]);

                string respuestaIA = completion.Content[0].Text;

                // 4. Devolver la respuesta en el formato exacto que API Gateway exige
                return new APIGatewayProxyResponse
                {
                    StatusCode = 200,
                    Body = respuestaIA,
                    Headers = new Dictionary<string, string> { { "Content-Type", "text/plain" } }
                };
            }
            catch (Exception ex)
            {
                // Si algo falla, escupimos el error real para verlo en la pantalla
                return new APIGatewayProxyResponse
                {
                    StatusCode = 500,
                    Body = "Error interno en Lambda: " + ex.Message
                };
            }
        }
    }
}