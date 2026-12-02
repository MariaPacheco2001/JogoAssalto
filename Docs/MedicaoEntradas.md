# Medição das duas entradas (GDD)

Ferramenta: `GolpeCalculado/Assets/_GolpeCalculado/Editor/MedicaoEntradas.cs` (menu **Golpe Calculado › Medir as duas entradas (Normal)**, ou em batch com `-executeMethod MedicaoEntradas.Run -medicao <ficheiro.txt>`).

## Método

- Nível Normal, com os dois vigilantes. Um jogador automático faz o caminho até **apanhar** e até **instalar** o fusível.
  - Portão de cargas: pé-de-cabra → portão → fusível → chave do escritório → porta do escritório → tomada.
  - Porta de serviço: pé-de-cabra → chave de serviço → porta de serviço → chave do escritório → fusível → porta do escritório → tomada.
- 16 execuções por entrada e modo, com partidas desfasadas ao longo de uma volta das rondas (96 s).
  - **Direto:** anda sem esperar (8 momentos × andar e correr).
  - **Cauteloso:** a andar (16 momentos). No início de cada troço espera enquanto **vê** um vigilante (linha de vista até ele) ao alcance de deteção do nível e virado para si ou para o troço; depois faz o troço sem parar. Só usa o que um jogador veria. Cada espera dura no máximo 60 s.
- "Visto antes de entrar" conta só o caminho no pátio até abrir o portão ou a porta de serviço.
  - **Cauteloso com coberturas (desde 2026-12-02, nas duas entradas):** dentro do armazém passa pelas coberturas que ficam perto do caminho (desvio até 14 m), agacha-se e só avança depois de ver um vigilante e de 6 s seguidos sem nenhum virado para si ou para o troço (num troço com menos de 12 m basta 1 s). Se um troço estiver à vista de um vigilante, esconde-se na cobertura mais próxima, se houver uma a menos de 12 m. Agachado vê a partir de 0,9 m. Cada espera numa cobertura dura no máximo 90 s.
- O jogador automático não foge quando é visto (modo de teste, sem captura).

## Nota para o GDD

A porta de serviço elimina o ruído da entrada à custa de tempo e esperas. Com as três coberturas (vestiário, Corredor B e Oficina C), passou a ser discreta também no interior para quem joga com cautela: agachado atrás delas, o jogador espera que o vigilante passe e só depois avança. No Normal, o modo cauteloso da medição, que agora usa as coberturas e a postura agachada, foi visto em 4 de 16 execuções (antes 16 de 16). Em 3 dessas 4, foi visto pela primeira vez ainda no pátio. O preço é o tempo: 176,6 s em média até instalar o fusível, contra 68,2 s antes.

O portão de cargas continua a ser a rota rápida e barulhenta: 55,1 s a andar sem esperas, o ruído atrai um vigilante em 10 de 16 execuções e o jogador é visto em todas, mesmo quando usa as coberturas. Quem avança sem esperar também é visto em todas as execuções pela porta de serviço.

O jogador automático continua a não usar os quadros nem as distrações, por isso a medição não mostra o efeito deles na discrição. A descida junta o efeito das coberturas e o da nova forma de esperar, que não foram medidos em separado.

## Com três coberturas no caminho interior da porta de serviço — 2026-12-02

Três pilhas de paletes com caixas, com 0,88 m de altura, em "Ambiente da missão/Coberturas": vestiário (12,6; 56,5), Corredor B (31,1; 22,8) e Oficina C (47,4; 3,3). As coordenadas são as do ponto onde o jogador espera agachado.

| Entrada | Modo | Apanhar o fusivel | Instalar o fusivel | Ruido atraiu um vigilante | Visto (execucoes) | Visto antes de entrar | Visto pelo V1 / V2 (execucoes) | Esperas (total / tempo) |
|---|---|---|---|---|---|---|---|---|
| Portao de cargas | direto | 22,6 s (22,6-22,6) a andar; 14,4 s (14,4-14,4) a correr | 55,1 s (55,1-55,1) a andar; 34,8 s (34,8-34,8) a correr | 10/16 (12 vezes) | 16/16 (28 vezes) | 0/16 | 16 / 4 | 0 / 0 s |
| Portao de cargas | cauteloso | 27,2 s (26,2-31,7) | 114,9 s (93,2-155,1) | 10/16 (11 vezes) | 16/16 (63 vezes) | 0/16 | 16 / 11 | 92 / 734 s |
| Porta de servico | direto | 46,4 s (46,4-46,4) a andar; 29,1 s (29,1-29,1) a correr | 63,9 s (63,9-63,9) a andar; 40,3 s (40,3-40,3) a correr | 4/16 (7 vezes) | 16/16 (50 vezes) | 4/16 | 16 / 4 | 0 / 0 s |
| Porta de servico | cauteloso | 113,3 s (69,2-147,0) | 176,6 s (130,4-211,7) | 0/16 (0 vezes) | 4/16 (8 vezes) | 3/16 | 1 / 3 | 114 / 1575 s |

Antes → depois (antes = tabela de 2026-12-01, abaixo, sem coberturas; o modo cauteloso de antes não sabia usá-las):

| Entrada | Modo | Apanhar | Instalar | Ruído atraiu | Visto | Visto antes de entrar | Visto por V1 / V2 |
|---|---|---|---|---|---|---|---|
| Portão de cargas | direto | igual | igual | 10/16 → 10/16 | 16/16 (28) → 16/16 (28) | 0/16 → 0/16 | 16/4 → 16/4 |
| Portão de cargas | cauteloso | 23,0 → 27,2 s | 55,6 → 114,9 s | 10/16 → 10/16 | 16/16 (25) → 16/16 (63) | 0/16 → 0/16 | 16/3 → 16/11 |
| Porta de serviço | direto | 46,5 → 46,4 s | 64,0 → 63,9 s | 4/16 → 4/16 | 16/16 (41) → 16/16 (50) | 4/16 → 4/16 | 16/4 → 16/4 |
| Porta de serviço | cauteloso | 50,4 → 113,3 s | 68,2 → 176,6 s | 0/16 → 0/16 | 16/16 (40) → 4/16 (8) | 3/16 → 3/16 | 16/3 → 1/3 |

- A porta de serviço passa a ser discreta no interior para quem usa as coberturas e espera. Em três das quatro execuções em que foi visto, o jogador foi visto pela primeira vez ainda no pátio, pelo Vigilante 2; na outra, pelo Vigilante 1 logo depois de entrar, perto da porta de serviço.
- O portão continua a ser o mais rápido e o único que atrai vigilantes com ruído no modo cauteloso, e é visto em todas as execuções. O modo cauteloso também usa as coberturas do interior depois de entrar por aí, e as esperas aumentaram o número de vezes que foi visto.
- O jogador direto, que não usa as coberturas, continua a ser visto 16/16 pelas duas entradas.

## Antes e depois das animações de estado dos vigilantes — 2026-12-01

As duas entradas medidas no commit anterior às animações (3c0aa1e + símbolo do PPv2) e de novo com as animações, os gestos e os passos 3D. As 64 execuções deram exatamente os mesmos números linha a linha, por isso a tabela vale para as duas medições.

| Entrada | Modo | Apanhar o fusivel | Instalar o fusivel | Ruido atraiu um vigilante | Visto (execucoes) | Visto antes de entrar | Visto pelo V1 / V2 (execucoes) | Esperas (total / tempo) |
|---|---|---|---|---|---|---|---|---|
| Portao de cargas | direto | 22,6 s (22,6-22,6) a andar; 14,4 s (14,4-14,4) a correr | 55,1 s (55,1-55,1) a andar; 34,8 s (34,8-34,8) a correr | 10/16 (12 vezes) | 16/16 (28 vezes) | 0/16 | 16 / 4 | 0 / 0 s |
| Portao de cargas | cauteloso | 23,0 s (22,6-27,9) | 55,6 s (55,1-60,4) | 10/16 (11 vezes) | 16/16 (25 vezes) | 0/16 | 16 / 3 | 5 / 8 s |
| Porta de servico | direto | 46,5 s (46,5-46,5) a andar; 29,2 s (29,2-29,2) a correr | 64,0 s (64,0-64,0) a andar; 40,3 s (40,3-40,3) a correr | 4/16 (5 vezes) | 16/16 (41 vezes) | 4/16 | 16 / 4 | 0 / 0 s |
| Porta de servico | cauteloso | 50,4 s (46,5-63,9) | 68,2 s (64,0-81,3) | 0/16 (0 vezes) | 16/16 (40 vezes) | 3/16 | 16 / 3 | 23 / 68 s |

Em relação às tabelas de 2026-11-30 abaixo, os tempos do caminho direto são iguais. As pequenas diferenças no modo cauteloso e nas contagens (por exemplo, serviço cauteloso 50,6 → 50,4 s) já existiam antes das animações. Vêm de commits anteriores: o portão nunca tinha sido medido com o Vigilante 2 a 1,8 m/s, e entretanto entraram os minijogos e a iluminação.

## Porta de serviço com o Vigilante 2 a 1,8 m/s em ronda no Normal (visão 12 m, perseguição 3,8 m/s) — 2026-11-30

Só a porta de serviço (`-entrada servico`). O portão não foi medido de novo.

| Entrada | Modo | Apanhar o fusivel | Instalar o fusivel | Ruido atraiu um vigilante | Visto (execucoes) | Visto antes de entrar | Visto pelo V1 / V2 (execucoes) | Esperas (total / tempo) |
|---|---|---|---|---|---|---|---|---|
| Porta de servico | direto | 46,5 s (46,5-46,5) a andar; 29,2 s (29,2-29,2) a correr | 64,0 s a andar; 40,3 s (40,3-40,3) a correr | 4/16 (7 vezes) | 16/16 (38 vezes) | 4/16 | 16 / 4 | 0 / 0 s |
| Porta de servico | cauteloso | 50,6 s (46,5-64,1) | 68,6 s (64,0-81,6) | 0/16 (0 vezes) | 16/16 (35 vezes) | 3/16 | 16 / 3 | 23 / 73 s |

Antes (ronda a 1,5 m/s) → agora (1,8 m/s), porta de serviço:

| Modo | Apanhar | Instalar | Ruído atraiu | Visto | Visto antes de entrar | Visto por V1 / V2 | Esperas (n.º / tempo) |
|---|---|---|---|---|---|---|---|
| direto | 46,5 / 29,2 s → igual | 64,0 / 40,3 s → igual | 5/16 → 4/16 | 16/16 → 16/16 | 6/16 → 4/16 | 16/6 → 16/4 | – |
| cauteloso | 53,9 → 50,6 s | 71,8 → 68,6 s | 0/16 → 0/16 | 16/16 → 16/16 | 4/16 → 3/16 | 16/4 → 16/3 | 39/126 s → 23/73 s |

## Resultados com o Vigilante 2 mais leve no Normal (ronda 1,5 m/s, visão 12 m, perseguição 3,8 m/s) — 2026-11-30

| Entrada | Modo | Apanhar o fusivel | Instalar o fusivel | Ruido atraiu um vigilante | Visto (execucoes) | Visto antes de entrar | Visto pelo V1 / V2 (execucoes) | Esperas (total / tempo) |
|---|---|---|---|---|---|---|---|---|
| Portao de cargas | direto | 22,6 s (22,6-22,6) a andar; 14,4 s (14,4-14,4) a correr | 55,1 s (55,1-55,1) a andar; 34,8 s (34,8-34,8) a correr | 10/16 (13 vezes) | 16/16 (27 vezes) | 0/16 | 16 / 3 | 0 / 0 s |
| Portao de cargas | cauteloso | 22,8 s (22,6-24,5) | 55,8 s (55,1-60,0) | 10/16 (13 vezes) | 16/16 (27 vezes) | 0/16 | 16 / 4 | 8 / 11 s |
| Porta de servico | direto | 46,5 s (46,5-46,5) a andar; 29,2 s (29,2-29,2) a correr | 64,0 s (64,0-64,0) a andar; 40,3 s (40,3-40,3) a correr | 5/16 (7 vezes) | 16/16 (40 vezes) | 6/16 | 16 / 6 | 0 / 0 s |
| Porta de servico | cauteloso | 53,9 s (46,5-75,9) | 71,8 s (64,0-93,3) | 0/16 (0 vezes) | 16/16 (47 vezes) | 4/16 | 16 / 4 | 39 / 126 s |

## Resultados anteriores (Vigilante 2 com os valores do Vigilante 1) — 2026-11-29

| Entrada | Modo | Apanhar o fusivel | Instalar o fusivel | Ruido atraiu um vigilante | Visto (execucoes) | Visto antes de entrar | Visto pelo V1 / V2 (execucoes) | Esperas (total / tempo) |
|---|---|---|---|---|---|---|---|---|
| Portao de cargas | direto | 22,6 s (22,6-22,6) a andar; 14,4 s (14,4-14,4) a correr | 55,1 s (55,1-55,1) a andar; 34,8 s (34,8-34,8) a correr | 10/16 (12 vezes) | 16/16 (28 vezes) | 0/16 | 16 / 4 | 0 / 0 s |
| Portao de cargas | cauteloso | 23,1 s (22,6-27,9) | 55,5 s (55,1-60,4) | 10/16 (11 vezes) | 16/16 (24 vezes) | 0/16 | 16 / 3 | 5 / 7 s |
| Porta de servico | direto | 46,5 s a andar; 29,2 s (29,2-29,2) a correr | 64,0 s a andar; 40,3 s (40,3-40,3) a correr | 4/16 (5 vezes) | 16/16 (38 vezes) | 4/16 | 16 / 4 | 0 / 0 s |
| Porta de servico | cauteloso | 51,3 s (46,5-63,9) | 68,9 s (64,0-81,3) | 0/16 (0 vezes) | 16/16 (40 vezes) | 3/16 | 16 / 3 | 22 / 79 s |

## Execuções (medição de 2026-11-30)

```
Portao de cargas direto fase 0 a andar: apanhar 22,6 s, instalar 55,1 s, ruido 2, visto V1 1 V2 1, esperas 0 (0,0 s) · visto em V1@11;7 V2@30;14
Portao de cargas direto fase 0 a correr: apanhar 14,4 s, instalar 34,8 s, ruido 1, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@12;8
Portao de cargas direto fase 1 a andar: apanhar 22,6 s, instalar 55,1 s, ruido 1, visto V1 1 V2 1, esperas 0 (0,0 s) · visto em V2@10;7 V1@30;10
Portao de cargas direto fase 1 a correr: apanhar 14,4 s, instalar 34,8 s, ruido 2, visto V1 3 V2 3, esperas 0 (0,0 s) · visto em V2@11;7 V1@16;9 V2@40;10 V1@30;13 V1@18;53 V2@22;48
Portao de cargas direto fase 2 a andar: apanhar 22,6 s, instalar 55,1 s, ruido 2, visto V1 3 V2 0, esperas 0 (0,0 s) · visto em V1@15;9 V1@37;10 V1@21;49
Portao de cargas direto fase 2 a correr: apanhar 14,4 s, instalar 34,8 s, ruido 1, visto V1 2 V2 0, esperas 0 (0,0 s) · visto em V1@22;9 V1@31;11
Portao de cargas direto fase 3 a andar: apanhar 22,6 s, instalar 55,1 s, ruido 1, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@15;9
Portao de cargas direto fase 3 a correr: apanhar 14,4 s, instalar 34,8 s, ruido 1, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@12;8
Portao de cargas direto fase 4 a andar: apanhar 22,6 s, instalar 55,1 s, ruido 0, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@32;11
Portao de cargas direto fase 4 a correr: apanhar 14,4 s, instalar 34,8 s, ruido 0, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@24;22
Portao de cargas direto fase 5 a andar: apanhar 22,6 s, instalar 55,1 s, ruido 0, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@23;9
Portao de cargas direto fase 5 a correr: apanhar 14,4 s, instalar 34,8 s, ruido 0, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@32;11
Portao de cargas direto fase 6 a andar: apanhar 22,6 s, instalar 55,1 s, ruido 1, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@13;9
Portao de cargas direto fase 6 a correr: apanhar 14,4 s, instalar 34,8 s, ruido 1, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@11;7
Portao de cargas direto fase 7 a andar: apanhar 22,6 s, instalar 55,1 s, ruido 0, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@27;10
Portao de cargas direto fase 7 a correr: apanhar 14,4 s, instalar 34,8 s, ruido 0, visto V1 2 V2 0, esperas 0 (0,0 s) · visto em V1@41;10 V1@46;10
Portao de cargas cauteloso fase 0: apanhar 22,6 s, instalar 58,0 s, ruido 2, visto V1 1 V2 2, esperas 1 (2,9 s) · visto em V1@11;7 V2@32;11 V2@26;19
Portao de cargas cauteloso fase 1: apanhar 23,4 s, instalar 60,0 s, ruido 2, visto V1 2 V2 1, esperas 3 (5,0 s) · visto em V2@10;7 V1@11;8 V1@30;14
Portao de cargas cauteloso fase 2: apanhar 24,5 s, instalar 56,9 s, ruido 1, visto V1 1 V2 1, esperas 1 (1,9 s) · visto em V2@10;7 V1@28;10
Portao de cargas cauteloso fase 3: apanhar 23,1 s, instalar 55,5 s, ruido 1, visto V1 1 V2 1, esperas 1 (0,5 s) · visto em V2@10;7 V1@22;9
Portao de cargas cauteloso fase 4: apanhar 22,6 s, instalar 55,1 s, ruido 2, visto V1 3 V2 0, esperas 0 (0,0 s) · visto em V1@15;9 V1@37;10 V1@21;49
Portao de cargas cauteloso fase 5: apanhar 22,6 s, instalar 55,1 s, ruido 1, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@14;9
Portao de cargas cauteloso fase 6: apanhar 22,6 s, instalar 55,1 s, ruido 1, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@15;9
Portao de cargas cauteloso fase 7: apanhar 22,6 s, instalar 55,1 s, ruido 0, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@26;19
Portao de cargas cauteloso fase 8: apanhar 22,6 s, instalar 55,1 s, ruido 0, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@32;11
Portao de cargas cauteloso fase 9: apanhar 22,6 s, instalar 55,2 s, ruido 0, visto V1 2 V2 0, esperas 1 (0,1 s) · visto em V1@32;11 V1@26;19
Portao de cargas cauteloso fase 10: apanhar 22,6 s, instalar 55,1 s, ruido 0, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@23;9
Portao de cargas cauteloso fase 11: apanhar 22,6 s, instalar 55,1 s, ruido 1, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@12;8
Portao de cargas cauteloso fase 12: apanhar 23,4 s, instalar 55,9 s, ruido 1, visto V1 1 V2 0, esperas 1 (0,8 s) · visto em V1@11;8
Portao de cargas cauteloso fase 13: apanhar 22,6 s, instalar 55,1 s, ruido 1, visto V1 2 V2 0, esperas 0 (0,0 s) · visto em V1@15;9 V1@37;10
Portao de cargas cauteloso fase 14: apanhar 22,6 s, instalar 55,1 s, ruido 0, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@27;10
Portao de cargas cauteloso fase 15: apanhar 22,6 s, instalar 55,1 s, ruido 0, visto V1 2 V2 0, esperas 0 (0,0 s) · visto em V1@20;9 V1@41;10
Porta de servico direto fase 0 a andar: apanhar 46,5 s, instalar 64,0 s, ruido 0, visto V1 2 V2 1, esperas 0 (0,0 s) · visto em V2@7;19 V1@26;20 V1@43;10
Porta de servico direto fase 0 a correr: apanhar 29,2 s, instalar 40,3 s, ruido 0, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@39;10
Porta de servico direto fase 1 a andar: apanhar 46,5 s, instalar 64,0 s, ruido 0, visto V1 2 V2 1, esperas 0 (0,0 s) · visto em V2@7;18 V1@21;38 V1@43;10
Porta de servico direto fase 1 a correr: apanhar 29,2 s, instalar 40,3 s, ruido 1, visto V1 3 V2 1, esperas 0 (0,0 s) · visto em V2@7;10 V1@27;18 V1@31;12 V1@30;25
Porta de servico direto fase 2 a andar: apanhar 46,5 s, instalar 64,0 s, ruido 0, visto V1 2 V2 2, esperas 0 (0,0 s) · visto em V2@8;44 V2@11;51 V1@17;51 V1@43;10
Porta de servico direto fase 2 a correr: apanhar 29,2 s, instalar 40,3 s, ruido 1, visto V1 4 V2 2, esperas 0 (0,0 s) · visto em V2@7;24 V1@21;38 V1@25;21 V1@33;11 V2@28;23 V1@31;27
Porta de servico direto fase 3 a andar: apanhar 46,5 s, instalar 64,0 s, ruido 0, visto V1 2 V2 0, esperas 0 (0,0 s) · visto em V1@22;31 V1@43;10
Porta de servico direto fase 3 a correr: apanhar 29,2 s, instalar 40,3 s, ruido 2, visto V1 3 V2 1, esperas 0 (0,0 s) · visto em V2@9;48 V1@17;52 V1@30;13 V1@40;10
Porta de servico direto fase 4 a andar: apanhar 46,5 s, instalar 64,0 s, ruido 0, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@41;10
Porta de servico direto fase 4 a correr: apanhar 29,2 s, instalar 40,3 s, ruido 1, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@21;40
Porta de servico direto fase 5 a andar: apanhar 46,5 s, instalar 64,0 s, ruido 0, visto V1 2 V2 0, esperas 0 (0,0 s) · visto em V1@32;11 V1@44;10
Porta de servico direto fase 5 a correr: apanhar 29,2 s, instalar 40,3 s, ruido 2, visto V1 3 V2 0, esperas 0 (0,0 s) · visto em V1@29;16 V1@30;14 V1@30;25
Porta de servico direto fase 6 a andar: apanhar 46,5 s, instalar 64,0 s, ruido 0, visto V1 2 V2 0, esperas 0 (0,0 s) · visto em V1@23;25 V1@26;19
Porta de servico direto fase 6 a correr: apanhar 29,2 s, instalar 40,3 s, ruido 0, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@32;11
Porta de servico direto fase 7 a andar: apanhar 46,5 s, instalar 64,0 s, ruido 0, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@21;41
Porta de servico direto fase 7 a correr: apanhar 29,2 s, instalar 40,3 s, ruido 0, visto V1 2 V2 0, esperas 0 (0,0 s) · visto em V1@23;25 V1@28;17
Porta de servico cauteloso fase 0: apanhar 48,7 s, instalar 74,3 s, ruido 0, visto V1 1 V2 3, esperas 4 (10,4 s) · visto em V2@7;19 V2@12;50 V1@23;25 V2@28;17
Porta de servico cauteloso fase 1: apanhar 60,4 s, instalar 77,9 s, ruido 0, visto V1 5 V2 1, esperas 4 (13,9 s) · visto em V2@7;23 V1@19;46 V1@22;32 V1@40;10 V1@29;16 V1@29;24
Porta de servico cauteloso fase 2: apanhar 54,4 s, instalar 71,9 s, ruido 0, visto V1 5 V2 1, esperas 4 (7,9 s) · visto em V2@7;23 V1@19;46 V1@22;32 V1@40;10 V1@29;16 V1@29;24
Porta de servico cauteloso fase 3: apanhar 48,2 s, instalar 65,7 s, ruido 0, visto V1 3 V2 1, esperas 2 (1,7 s) · visto em V2@8;33 V1@19;46 V1@22;31 V1@44;10
Porta de servico cauteloso fase 4: apanhar 75,9 s, instalar 93,3 s, ruido 0, visto V1 4 V2 0, esperas 7 (29,3 s) · visto em V1@37;10 V1@39;10 V1@29;16 V1@31;27
Porta de servico cauteloso fase 5: apanhar 69,9 s, instalar 87,3 s, ruido 0, visto V1 1 V2 0, esperas 7 (23,3 s) · visto em V1@37;10
Porta de servico cauteloso fase 6: apanhar 63,9 s, instalar 81,3 s, ruido 0, visto V1 1 V2 0, esperas 4 (17,4 s) · visto em V1@37;10
Porta de servico cauteloso fase 7: apanhar 57,9 s, instalar 75,3 s, ruido 0, visto V1 1 V2 0, esperas 4 (11,4 s) · visto em V1@37;10
Porta de servico cauteloso fase 8: apanhar 51,9 s, instalar 69,3 s, ruido 0, visto V1 4 V2 0, esperas 1 (5,3 s) · visto em V1@37;10 V1@39;10 V1@29;16 V1@31;27
Porta de servico cauteloso fase 9: apanhar 46,5 s, instalar 64,0 s, ruido 0, visto V1 4 V2 0, esperas 0 (0,0 s) · visto em V1@35;11 V1@39;10 V1@29;16 V1@31;27
Porta de servico cauteloso fase 10: apanhar 46,5 s, instalar 64,0 s, ruido 0, visto V1 2 V2 0, esperas 0 (0,0 s) · visto em V1@31;11 V1@43;10
Porta de servico cauteloso fase 11: apanhar 46,8 s, instalar 64,3 s, ruido 0, visto V1 1 V2 0, esperas 1 (0,3 s) · visto em V1@28;17
Porta de servico cauteloso fase 12: apanhar 46,5 s, instalar 64,0 s, ruido 0, visto V1 2 V2 0, esperas 0 (0,0 s) · visto em V1@23;24 V1@29;15
Porta de servico cauteloso fase 13: apanhar 46,5 s, instalar 64,0 s, ruido 0, visto V1 4 V2 0, esperas 0 (0,0 s) · visto em V1@22;34 V1@40;10 V1@29;16 V1@31;27
Porta de servico cauteloso fase 14: apanhar 51,3 s, instalar 68,7 s, ruido 0, visto V1 2 V2 0, esperas 1 (4,8 s) · visto em V1@19;46 V1@22;31
Porta de servico cauteloso fase 15: apanhar 46,5 s, instalar 64,0 s, ruido 0, visto V1 1 V2 0, esperas 0 (0,0 s) · visto em V1@18;48
```
