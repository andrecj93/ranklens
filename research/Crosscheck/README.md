# Crosscheck · Evitar uma pesquisa já concluída por outra equipa

A linha 441 da tabela de [Michael Rubinstein, Universidade de Waterloo, secção 5](https://www.math.uwaterloo.ca/~mrubinst/elliptic_curves/index.html#conditional) lista 16 pontos independentes. O teste de paridade do módulo [Sweep](../Sweep/README.md) dá um mínimo de 17 sob a igualdade de postos. Outra fonte já tinha 19 pontos explícitos **antes da publicação do manuscrito da OpenAI**.

A [curva 6378 do ICARM](https://elliptic-rank.icarm.cloud/curve/6378) atribui a descoberta a [ercumentyildirim, no desafio Layr](https://github.com/Layr-Labs/elliptic-rank-challenge-public/blob/9d958f88dda7872bd1660d3e2eee4f9bc65d8a9a/submission/board/1-19-m10-203427.ec). O utilizador apkorte registou os pontos no ICARM a 1 de novembro de 2026. A nossa contribuição é cruzar as fontes e verificar a relação entre as duas listas. Uma equipa à procura de um 17.º ponto pode consultar o resultado já publicado. O posto exato pode ser superior a 19.

## Comparação de 21 de dezembro de 2026

O programa cruza os modelos minimais das duas fontes pelos invariantes inteiros `c4` e `c6`. Para cada coincidência exige a igualdade dos cinco coeficientes e do condutor. Recalcula a equação para os pontos de ambas as listas. A verificação de independência neste módulo incide especificamente na linha 441.

| Medida na versão analisada | Contagem |
|---|---:|
| Curvas de Waterloo | 15 003 |
| Curvas do ICARM | 9 129 |
| Modelos em comum | 145 |
| Mínimo publicado igual nas duas fontes | 144 |
| Pontos verificados nas listas em comum, contando repetições entre fontes | 5 047 |
| Linhas assinaladas pelo teste de paridade | 1 178 |
| Dessas linhas, com exemplos suficientes já disponíveis no ICARM | 1 |
| Dessas linhas, sem cobertura suficiente nesta comparação | 1 177 |

As linhas 248, 14883, 14913, 14914 e 14992 não aparecem no ICARM nesta consulta. O [critério de admissão do ICARM](https://elliptic-rank.icarm.cloud/api) privilegia curvas pequenas em várias categorias. A ausência na lista não demonstra que o problema esteja em aberto. Este cruzamento histórico e seletivo não mede o desempenho preditivo da paridade.

## Reproduzir

Usar o SDK .NET 10 a partir desta pasta. O teste não envia quaisquer dados. Os dois comandos de transferência leem recursos públicos.

```sh
curl -fL https://raw.githubusercontent.com/mrubinst/elliptic-curves-by-rank/da1494a65f6c06430e17190b2f4ee09fcc5c9815/conditional/ten_point_lower_bound.tsv.gz -o ten_point_lower_bound.tsv.gz
curl -fL https://elliptic-rank.icarm.cloud/database.json -o database.json
dotnet build -c Release -m:1
dotnet run -c Release --no-build -- ten_point_lower_bound.tsv.gz database.json ../Sweep/signs.tsv --test > my-report.json
```

O [relatório de referência](report.json) inclui os três resumos SHA-256. A versão do ICARM lida a 21 de dezembro de 2026, às 01h12 UTC, tinha 22 727 424 bytes e SHA-256 `8bf7b755b71376b1c2e14375d77fa15b91898613ac1351cf99c064771f1e08c9`. O endereço serve uma base dinâmica. Se a versão mudar, `referenceSnapshot` passa a `false`. A contagem pode mudar, e o teste pode interromper-se se o formato, o condutor de alguma correspondência ou os pontos do exemplo deixarem de permitir os mesmos controlos. A reprodução byte a byte exige cópias com os mesmos resumos.

A opção `--test` também verifica que um ponto repetido ou o par de um ponto e do seu inverso não passam como independentes e que uma ordenada adulterada falha.

## Dois certificados independentes de BSD

O código prova que os 19 pontos do ICARM são independentes. Em seguida usa os 16 de Waterloo e acrescenta os pontos **4, 5 e 7** do ICARM, contando desde 1 na ordem publicada. Uma nova verificação certifica que os 19 pontos assim formados também são independentes. O processo não soma os dois limites e não demonstra um máximo.

Para cada conjunto, aplica o argumento de classes de quadrados descrito em [Waterloo](../Waterloo/README.md). O polinómio aqui é

$$
F(X)=4X^3+b_2X^2+2b_4X+b_6.
$$

A ausência de raízes módulo 13 implica irredutibilidade sobre os racionais e exclui pontos racionais de ordem 2. Para cada primo ímpar de boa redução e raiz simples t módulo p, o caráter quadrático de X−t produz um bit para cada ponto. Para X = n/d usa-se o caráter de (n−td)d, descartando o caso nulo. O relatório indica primo, raiz e bits, com **o primeiro ponto à esquerda**. A eliminação binária obtém posto 19 em cada certificado. Qualquer relação teria coeficientes pares e poderia ser dividida por dois repetidamente. Portanto, todos os coeficientes têm de ser nulos.

## Agradecimento

This research made use of the [Elliptic Curve Rank Leaderboard](https://elliptic-rank.icarm.cloud/acknowledge), maintained by the Institute for Computer-Aided Reasoning in Mathematics (ICARM) under U.S. National Science Foundation Grant DMS 2425401.
