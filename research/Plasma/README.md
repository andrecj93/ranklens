# Quando é que três ondas chegam?

Uma simulação pode conservar energia e, mesmo assim, colocá-la na onda errada. Este laboratório em C# ajuda a testar essa simplificação. Começa com duas ondas e acompanha a fração da energia inicial que passa para uma terceira. Serve para estudar um modelo de ondas de deriva e testar implementações numéricas.

## Experimentar

A partir de `research/`, com o SDK .NET 10, cria um ficheiro novo e abre-o no navegador. A demonstração funciona offline. O C# recalcula as previsões, verifica os dados de referência e incorpora as séries no HTML. O navegador reproduz 21 instantes por ensaio.

```sh
dotnet run -c Release --project Plasma -- export Plasma RankLensPlasma.html
```

1. **Mais amplitude** mostra o caso em que três ondas sobrestimam a energia final em 16,88 pontos percentuais.
2. **Quase exata** mostra uma transferência de 55,59% que seria ignorada se só fossem permitidas ressonâncias exatas.
3. **No limite** mostra a energia a subir e depois a descer. A aproximação com três ondas falha qualitativamente e a previsão com 20 pares também perde precisão.

## Calcular um caso novo

```sh
# Ux Uy Vx Vy numerador-de-F denominador-de-F amplitude tempo-final
dotnet run -c Release --project Plasma -- predict 1 -4 1 2 101 100 .01 100
dotnet run -c Release --project Plasma -- predict 1 -4 1 2 1 1 .04 100
dotnet run -c Release --project Plasma -- predict 1 -7 2 3 875 1 .01 300
```

`predict` calcula uma tríade isolada e duas projeções com 20 e 42 pares. `reduced.exact` indica se há ressonância exata. `network.samples` dá as frações de energia nos três modos de interesse. `sensitivity.reviewField` sugere verificar o campo quando as duas projeções diferem mais de **0,1 pontos percentuais** em qualquer dos 21 instantes. Escolhemos este limiar exploratório depois de observar os primeiros resultados. Não há garantia de erro quando o aviso está desligado.

Aceitam-se vetores não colineares com componentes horizontais positivas. O comprimento de K = U + V deve ficar estritamente entre os comprimentos das entradas. O exemplo de API seguinte usa uma referência ao projeto `Plasma.csproj`.

```csharp
using RankLens.Grid;
using RankLens.Plasma;

var u = new Wave(1, -4);
var v = new Wave(1, 2);
var triad = DriftWaves.Predict(u, v, 101, 100, .01, 100);
var net = Network.Solve(u, v, triad.F, .01, 100);
var review = Sensitivity.Measure(u, v, triad.F, .01, 100, net);
Console.WriteLine($"{triad.Exact}  {net.Samples[^1].E3:P3}  {review.ReviewField}");
```

Os limites da interface são $0.001\le F\le10^6$, $0<\epsilon\le1$, duração até 10 000 e componentes de U, V e K até 5 000 em valor absoluto. Os limites de passos e de conservação podem rejeitar casos dentro deste intervalo. Os modelos foram avaliados num conjunto pequeno de entradas. Valores aceites pela interface não representam um domínio de validade física.

## Medições

As percentagens representam a energia de K e do seu conjugado no instante final, dividida pela energia inicial de todo o campo. Os quatro exemplos seguintes têm U = (1,−4), V = (1,2), K = (2,−2) e tempo adimensional 100. A coluna de referência usa uma simulação de campo. As restantes colunas são previsões em C#.

| F | Amplitude | Três ondas | 20 pares | 42 pares | Referência |
|---:|---:|---:|---:|---:|---:|
| 1 | 0,01 | 58,0026% | 55,9920% | 55,9914% | 55,9914% |
| 1,01 | 0,01 | 57,5776% | 55,5931% | 55,5925% | 55,5925% |
| 1 | 0,02 | 92,9349% | 76,0458% | 76,0547% | 76,0554% |
| 1 | 0,04 | 99,8659% | 6,4542% | 5,7203% | 5,6162% |

- **Oito ensaios do [PhysicsKit 0.4.1](https://pypi.org/project/physicskit/0.4.1/)**, incluindo as primeiras três linhas. O maior erro absoluto final desceu de 16,8795 para 0,00957 pontos percentuais ao trocar a tríade por 20 pares. Entre as 168 amostras guardadas, o maior erro com 20 pares foi 0,02464 pontos. A referência usa grelha 64 × 64 e passo 0,125. Repetir com passo 0,0625, grelha 96 × 96 ou ambos alterou a percentagem final em até 0,00000341 pontos. Os ensaios principais retomam o estado a cada cinco unidades. Os 24 controlos avançam diretamente até ao fim.
- **Controlo independente** com remoção de aliasing quadrático pela regra estrita dos dois terços. Para seis destes ensaios, o [segundo programa](dealias.py) em NumPy deu uma diferença final máxima de 0,00000341 pontos face ao PhysicsKit. Usou grelhas 96 e 144 com passos 0,125 e 0,0625.
- **Teste de esforço** na última linha. A referência é o segundo programa em grelha 240 × 240, passo 0,0625. O resultado de 192 × 192 ao mesmo passo diferiu 0,000155 pontos. Este controlo mede sensibilidade espacial. O erro do cálculo de 20 pares foi 0,8380 pontos, cerca de 14,9% do valor de referência. Os 42 pares alteraram a previsão final em 0,7339 pontos e acionaram o aviso. O máximo da referência entre as amostras foi 30,89% em t = 25.
- **Quatro geometrias adicionais**, com F igual a 10, 175, 875 e 590/3. Para cada F, o [seletor](holdout.py) escolhe a primeira tríade primitiva da caixa de limite 60, ordenando por altura máxima e depois pelos vetores. Não consulta as energias. O tempo final é o menor entre 300 e $0.5/(|g|\sqrt{\alpha\beta})$. A comparação usa o segundo programa com grelha 144 × 144. Para F = 590/3 a passagem de 96 para 144 e a redução do passo mudaram o resultado em 0,00620 pontos. Uma diferença entre os modelos inferior à sensibilidade da referência não permite reivindicar esse nível de exatidão.

Consulta o [relatório completo](report.json), os [dados do PhysicsKit](reference/field.json), o [controlo independente](dealiased.json), o [teste de esforço](stress.json) e as [quatro geometrias](holdout.json). Os campos com sufixo `Pp` estão em pontos percentuais. Os restantes valores de energia são frações.

## Modelo, sinais e normalização

Seguimos a implementação de [Hasegawa–Mima do PhysicsKit](https://cpoli.github.io/physicskit/_modules/physicskit/plasma/turbulence.html), com a convenção do código da versão fixada. No quadrado periódico de lado $2\pi\sqrt F$, sem viscosidade nem forçamento externo,

$$
q=\nabla^2\phi-\phi,\qquad
\dot q=-(-\phi_y,\phi_x)\cdot\nabla q-\phi_y .
$$

Um índice $p=(x,y)$ do RankLens corresponde a $(-y,x)$ na grelha do PhysicsKit. O vetor de onda físico é esse índice dividido por $\sqrt F$. Definimos $D_p=1+|p|^2/F$, $\Omega_p=x/(\sqrt F D_p)$ e $A_p=\sqrt{D_p}\widehat\phi_p/\epsilon$ com a transformada normalizada pelo número de pontos. O sinal da parte linear é $+i\Omega_p A_p$. O programa de referência testa a derivada complexa inicial em U e o termo quadrático em K.

A rede inclui os índices $mU+nV$ com $0<|m|+|n|\le d$. Para $d=4$ e $d=6$ há, respetivamente, 20 e 42 pares conjugados. Somamos cada par de entradas distintas uma vez. Para $p+q=k$ o coeficiente de $A_p A_q$ é

$$
g(p,q,k)=\epsilon\,\frac{(p_x q_y-p_y q_x)(D_q-D_p)}{F\sqrt{D_pD_qD_k}} .
$$

Sejam $r=|U|^2$, $s=|K|^2$, $v=|V|^2$, $\alpha=(v-s)/(v-r)$ e $\beta=1-\alpha$. Inicializamos $A_U=\sqrt{\alpha}$, $A_V=\sqrt{\beta}$ e os respetivos conjugados. Os outros modos começam a zero. Assim, $|A_K|^2$ é a fração da energia inicial no par alvo. O C# controla a energia e a enstrofia nos instantes guardados.

Na tríade isolada retiramos as fases lineares das entradas e a soma dessas fases à saída. Com $g=g(U,V,K)$ e $\delta=\Omega_K-\Omega_U-\Omega_V$, obtemos

$$
\dot X=-g\alpha\overline Y Z,\qquad
\dot Y=-g\beta\overline X Z,\qquad
\dot Z=gXY+i\delta Z .
$$

A classificação da ressonância usa [Grid](../Grid/README.md) e um segundo teste de igualdade racional. O cálculo dinâmico usa RK4 em dupla precisão e aceita desvios de frequência. Em ressonância exata, verificamos $|Z|^2=\tanh^2(g\sqrt{\alpha\beta}\,t)$ para esta condição inicial. Com F = 1 na geometria principal, $1/18+1/6=2/9$. Com F = 1,01 a igualdade deixa de se verificar. Variar F altera também os comprimentos de onda e o acoplamento.

## Reproduzir

A partir de `research/`, o comando seguinte repete os cálculos em C# e testa os dados guardados.

```sh
dotnet run -c Release --project Plasma -- audit Plasma > my-report.json
```

Para recalcular as referências de raiz, usa Python 3.12 com NumPy 2.3.5 e uma pasta de saída nova. O primeiro script verifica o SHA-256 do pacote e do módulo, extrai temporariamente apenas `physicskit/plasma/turbulence.py` e executa-o sem alterações. O pacote de terceiros não está incluído no repositório.

```sh
dotnet build Grid -c Release
python3 -m pip download --only-binary=:all: --no-deps physicskit==0.4.1
mkdir rerun
python3 Plasma/physicskit_reference.py physicskit-0.4.1-py3-none-any.whl rerun/reference
python3 Plasma/dealias.py --jobs 3 > rerun/dealiased.json
python3 Plasma/dealias.py --stress --jobs 3 > rerun/stress.json
python3 Plasma/holdout.py --jobs 3 > rerun/holdout.json
cp Plasma/stress_frames.py Plasma/dealias.py rerun/
python3 rerun/stress_frames.py
dotnet run -c Release --project Plasma -- audit rerun > rerun/report.json
dotnet run -c Release --project Plasma -- export rerun Rerun.html
```

Os mapas representam o potencial elétrico em 64 × 64, arredondado a oito bits com uma escala por ensaio. No teste de esforço filtramos a imagem para índices de módulo inferior a 32 em cada direção. Os diagnósticos usam a resolução integral. O exportador testa a amplitude do modo alvo em cada um dos 189 mapas, com tolerância para o arredondamento.

A utilidade demonstrada é identificar simplificações problemáticas nestes ensaios numéricos. O estudo não mede tempos de produção, eficiência energética ou desempenho de um reator. Estas operações finitas são independentes da igualdade de postos de Birch e Swinnerton-Dyer. A [análise de postos](../Waterloo/README.md) explica onde essa hipótese entra no projeto.
