# RankLens Research · Onde vale a pena continuar a procurar?

Protótipo em C# e .NET 10. Estudo exploratório de 21 de dezembro de 2026. A pergunta é se podemos garantir a existência de um ponto racional independente dos já conhecidos, antes de calcular as suas coordenadas.

## Simulação de plasma

Com o [laboratório de plasma](Plasma/README.md) podes ver quando um modelo simples deixa de ser fiável. Abre o HTML no navegador e escolhe **No limite**. A energia da terceira onda aumenta e depois diminui. O cálculo com apenas três ondas continua a prever uma subida. Os nove ensaios são simulações em duas dimensões, independentes de BSD.

```sh
dotnet run -c Release --project Plasma -- export Plasma RankLensPlasma.html
```

O [relatório](Plasma/report.json) mostra também quatro combinações de ondas escolhidas pela pesquisa exata. Com F = 875 há ressonância exata, mas a terceira onda só recebe cerca de 0,00012% da energia inicial até ao instante 300. Com F = 1,01, noutra combinação, recebe 55,59% no instante 100 mesmo sem ressonância exata. As frequências, os vetores e as condições iniciais importam.

## Laboratório de ondas e pesquisa

O [explorador](Explorer/) mostra a transferência de energia num modelo de três ondas, permite comparar os tempos da pesquisa e consultar o estudo de Waterloo. Cria o ficheiro local com o SDK .NET 10 e abre-o no navegador. Não são necessárias transferências de dados para esta demonstração.

```sh
dotnet run -c Release --project Explorer -- Sweep/signs.tsv Sweep/report.json Waves/reference/regression.csv RankLensLab.html
```

| Experiência | Resultado e interpretação |
|---|---|
| [Grid](Grid/README.md) | 466 vetores de saída fixos e a mesma grelha de 5 000. A mediana de três execuções passou de 105,58 s para 0,329 s, usando um filtro modular. Ambos os métodos encontraram os mesmos 504 pares, dos quais 472 seguem as convenções do catálogo. O filtro funciona sem BSD. |
| [Search](Search/README.md) | 6 483 direções de ondas fora do catálogo. A taxa de sucesso do grupo com garantia foi superior no primeiro intervalo e inferior no segundo. Não há vantagem consistente para localizar rapidamente uma solução. |
| [Dynamics](Dynamics/README.md) | No exemplo 14, no instante adimensional 2 e com as condições iniciais escolhidas, a terceira onda recebe 45% da energia. A igualdade direta em vírgula flutuante elimina essa interação. Uma tolerância apropriada também a recupera. Não é uma medição num reator. |
| [Crosscheck](Crosscheck/README.md) | Na linha 441, o ICARM já listava 19 pontos em novembro. Conseguimos acrescentar os pontos n.º 4, 5 e 7 aos 16 de Waterloo e verificar a independência dos 19 sem usar BSD. |

O ganho de velocidade foi medido contra o nosso próprio método exaustivo e apenas para os vetores de saída que constam do artigo. O ensaio não mede o tempo de enumerar todos os vetores de saída possíveis. O teste de raio finito reproduz 308 544 valores positivos distintos do parâmetro F e as dez contagens específicas indicadas no artigo. Duas contagens agregadas coincidem sob uma convenção diferente e o total bruto de candidatos continua por reconciliar. Ver [detalhes da comparação](Dynamics/README.md#reconciling-the-published-counts).

## Resultados de Waterloo

A tabela de [Michael Rubinstein, Universidade de Waterloo, secção 5](https://www.math.uwaterloo.ca/~mrubinst/elliptic_curves/index.html#conditional) contém 15 003 curvas de posto incompletamente determinado, obtidas pela construção de Mestre. Usámos o ficheiro de limites inferiores de 9 de dezembro de 2026. **Não usámos** o outro ficheiro de 191 curvas com limites dependentes da hipótese de Riemann generalizada.

Na linha 248, contando o cabeçalho, os autores publicaram um mínimo de 16 e um máximo de 17. O módulo [Waterloo](Waterloo/README.md) verifica os 16 pontos e a sua independência, calcula o sinal −1 e aplica a igualdade de postos da [formalização da OpenAI](https://github.com/openai/math/blob/25d68c071b4859f800ddbe07a3d51f37830104d2/lean/docs/386.md). A equação funcional implica que o posto analítico é ímpar. A igualdade transfere essa propriedade para o posto racional. O mínimo passa a 17. **Aceitando também o máximo de Waterloo, o posto é exatamente 17.** Não recalculámos o máximo nem obtivemos as coordenadas do 17.º ponto.

O módulo [Sweep](Sweep/README.md) verificou 277 544 pontos nas 15 003 curvas e aplicou a regra de paridade aos limites inferiores. O PARI/GP 2.17.2 calculou os sinais. O programa em C# verificou a independência dos pontos nas 1 178 linhas em que o mínimo sobe, com aritmética exata. A [lista de trabalho](Sweep/priority.csv) e o [resumo](Sweep/report.json) permitem escolher as curvas a estudar.

| Mínimo publicado | Curvas analisadas | Curvas em que o mínimo sobe uma unidade |
|---:|---:|---:|
| 13 | 5 | 0 |
| 14 | 8 | 0 |
| 15 | 164 | 9 |
| 16 | 372 | 61 |
| 17 | 1 520 | 307 |
| 18 | 3 025 | 590 |
| 19 | 9 526 | 207 |
| 20 | 372 | 4 |
| 21 | 11 | 0 |
| **Total** | **15 003** | **1 178** |

Ao cruzar as 1 178 prioridades com 9 129 registos do ICARM, ficou uma já coberta e 1 177 sem confirmação nessa fonte. A ausência nessa base não prova ineditismo. Só uma das linhas de Waterloo tem um limite superior explícito. Para as restantes linhas selecionadas, garantimos um mínimo maior. Uma curva que não aparece na lista pode ter mais pontos independentes. Nas curvas selecionadas sabemos que outra direção independente existe sob a premissa indicada. Não sabemos se a procura será rápida, e não medimos qualquer poupança de tempo.

O posto é o número máximo de pontos independentes, não o número total de soluções. Um posto positivo já implica infinitos pontos. O ganho consiste em detetar que as combinações dos pontos disponíveis e da torção não esgotam todas as soluções.

## Porque interessa a prova?

A ideia de passar do sinal à paridade é anterior ao manuscrito. Antes já se conseguia calcular o sinal e aplicar a regra como hipótese ou demonstrar resultados específicos por outros métodos. A contribuição do novo resultado, se confirmado, é justificar este passo em geral sobre os racionais. Ver [Dujella, adenda às pp. 66–70](https://web.math.pmf.unizg.hr/~duje/diophell-errata.html) e [Cowland Kellock e Dokchitser](https://arxiv.org/pdf/2303.07883).

O protótipo toma a igualdade de postos como premissa matemática. Não executa a demonstração em Lean, não constitui validação independente dessa demonstração e não estabelece prioridade científica para as conclusões individuais. A comparação é feita com uma versão datada da tabela pública.

## Teste independente em física computacional

[Waves](Waves/README.md) testa a mesma regra em curvas associadas a um modelo idealizado de ondas de Rossby. Das 472 combinações do [catálogo de Hayat e coautores](https://arxiv.org/pdf/1804.03092), extraímos direções de ondas e aplicámos filtros explícitos. Em 127 direções selecionadas a regra prevê uma solução independente adicional. Verificámos exemplos explícitos nas 127, sem precisar de BSD para os confirmar. Usámos PARI/GP na procura de exemplos. A demonstração em C# gera dois exemplos a partir de uma das combinações publicadas e verifica a sua independência face aos pontos de partida.

O ficheiro [regression.csv](Waves/reference/regression.csv) contém quatro testes para programas de enumeração. Por exemplo, a primeira combinação deve ficar de fora quando o limite é 5 024 e entrar quando é 5 025. A tabela original acaba em 5 000 e está correta quanto a essa exclusão. Os métodos de [Kopp](https://doi.org/10.1137/16M1077593) já permitiam gerar esses casos. A comparação direta com `double` falhou em 105 dos 472 casos no nosso teste de controlo. Comparar contas exatas resolve esse erro sem depender de BSD.

Não demonstrámos uma melhoria em previsões meteorológicas, nem um efeito direto na vida quotidiana. A aplicação imediata é apoiar a escolha de problemas de investigação e testar software científico.

## Experimentar

O SDK .NET 10 é suficiente para a demonstração e para gerar o explorador offline com os resultados já incluídos. Executar na pasta deste documento. Para cada execução escolher nomes de saída ainda inexistentes.

```sh
dotnet run -c Release --project Waves -- demo
dotnet run -c Release --project Explorer -- Sweep/signs.tsv Sweep/report.json Waves/reference/regression.csv resultados.html
```

O explorador abre no navegador sem servidor ou ligação à Internet. Permite consultar as 15 003 linhas, alternar entre a tabela e a dedução e variar o limite dos quatro testes. O navegador apresenta os resultados da auditoria. Para repetir os cálculos é preciso o ficheiro original.

```sh
curl -fL https://raw.githubusercontent.com/mrubinst/elliptic-curves-by-rank/da1494a65f6c06430e17190b2f4ee09fcc5c9815/conditional/ten_point_lower_bound.tsv.gz -o dados.gz
dotnet run -c Release --project Waterloo -- dados.gz --test
dotnet run -c Release --project Sweep -- dados.gz Sweep/signs.tsv lista.csv
```

Para verificar os sinais de origem, consultar [Sweep](Sweep/README.md). O cálculo usa o PARI/GP e um auxiliar opcional em Python sem dependências externas. Para verificar toda a análise em Linux com Bash, curl e Poppler, depois de obter `dados.gz`, executar

```sh
curl -fL https://arxiv.org/pdf/1804.03092 -o artigo.pdf
pdftotext -raw -f 8 -l 11 artigo.pdf apendice.txt
bash verify.sh dados.gz apendice.txt
```

Os ficheiros originais ficam nas fontes indicadas. As verificações fixam a versão por SHA-256. Os testes comparam os relatórios com as saídas de referência e rejeitam dados truncados ou inconsistentes. Várias notas técnicas estão em inglês para facilitar a revisão por outros investigadores.

O [código tem licença MIT](LICENSE). Os trabalhos e dados de terceiros conservam os seus termos de utilização.

## Verificar as extensões

A solução `RankLens.Research.slnx` agrupa os nove projetos. Em Linux, depois de obter os dados de Waterloo e o texto do artigo, podes incluir a comparação com a versão corrente do ICARM.

```sh
curl -fL https://elliptic-rank.icarm.cloud/database.json -o database.json
bash verify.sh dados.gz apendice.txt database.json
python3 Search/check.py
```

O último comando é opcional e exige Python e PARI/GP. O programa de verificação rápido não repete o ensaio exaustivo dos 466 vetores, que é mais demorado. Para refazer esse ensaio usa os comandos de [Grid](Grid/README.md). O explorador apresenta as medições guardadas na versão do código que compilaste. Os novos ficheiros de saída não substituem o histórico automaticamente.
