# RankLens em português

A [LMFDB](https://www.lmfdb.org/L/2/13888/1.1/c1/0/8/Reliability) documentou uma dúvida muito concreta sobre a curva 234446.a1. O posto analítico era 2 ou 4? O modo interativo permite descobrir que parte da resposta se consegue calcular em C# e onde entra a igualdade de Birch e Swinnerton-Dyer (BSD).

## Abrir o laboratório

Com o [SDK do .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0) instalado, abre um terminal na pasta que contém `RankLens.slnx` e executa

```sh
dotnet run -c Release --project src/RankLens -- lab
```

Abre [o laboratório local](http://127.0.0.1:5187/). Se necessário, seleciona **PT** no topo da página. Para fechar o servidor, usa Ctrl+C.

Podes também criar uma demonstração para partilhar com uma turma. Escolhe um nome de ficheiro que ainda não exista.

```sh
dotnet run -c Release --project src/RankLens -- export RankLens.html
```

O HTML funciona sem internet num navegador com JavaScript. Leva os resultados pré-calculados em C# da curva e das áreas de 1 a 200. Para refazer as contas, usa o projeto .NET.

## Uma experiência de cinco minutos

1. **Desativa «Aplicar a igualdade dos postos de BSD».** O primeiro cálculo verifica quatro pontos independentes. O posto algébrico é pelo menos 4. O segundo cálculo mostra que a quarta derivada da função completada é positiva. Por isso, o posto analítico é no máximo 4. Os limites dizem respeito a grandezas diferentes.
2. **Volta a ativar a igualdade.** Os limites passam a aplicar-se ao mesmo número. Esse número só pode ser 4. Concluímos que a segunda derivada da função L em 1 é exatamente zero. A [justificação matemática](curve.md) inclui o controlo do erro.
3. **Explora as áreas.** Em 1, as contagens excluem uma solução. Em 157, há um exemplo com frações enormes que o programa verifica com inteiros. Em 194, a pesquisa limitada não encontra os lados. O [critério de Tunnell](congruent.md), combinado com a igualdade de BSD, garante a existência.
4. **Abre «Verificar prova».** O interruptor anterior aplica uma hipótese matemática. Só uma execução completa dos verificadores externos pode dar o estado «Verificado localmente».

## Repetir a verificação formal

Em Linux x64 ou WSL2 x64, instala o SDK do .NET 10, Bash, curl, GNU tar, zstd, awk e sha256sum. Reserva 15 GB de disco e, de preferência, 16 GB de RAM. Lê o [guia de verificação](replay.md) antes de executar ficheiros externos.

```sh
bash scripts/prepare-proof.sh
dotnet run -c Release --project src/RankLens -- replay proof-data
```

O programa verifica a integridade dos ficheiros. Primeiro exige que o enunciado sozinho seja rejeitado por falta de prova. Depois, dois verificadores externos do Lean têm de aceitar a solução para o enunciado exato. Para repetir estes passos e abrir o laboratório com o resultado da própria execução, usa

```sh
dotnet run -c Release --project src/RankLens -- lab --proof proof-data
```

Podes consultar o [relatório real da execução](evidence/replay.json), o [registo dos verificadores](evidence/checks.log) e os [resultados da curva](evidence/curve.json). O laboratório nunca usa estes ficheiros para indicar que uma verificação local passou.

Esta verificação incide na [igualdade dos postos sobre os racionais](https://github.com/openai/math/blob/25d68c071b4859f800ddbe07a3d51f37830104d2/lean/docs/386.md). A fórmula geral do primeiro coeficiente não nulo fica fora do teste. O código C# de aplicação tem testes próprios. A demonstração formal original é da OpenAI.

[Voltar ao README](../README.md)
