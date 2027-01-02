# Letra da música no cartão do notch

Conversa com o Gustavo em 01/01/2027. Maquete: `docs/superpowers/mockups/2027-01-01-letra-da-musica.html`.

## 1. Por quê

Com música tocando, ele quer ler a letra acompanhando o tempo. Decisão dele: **a letra só aparece com o mouse em cima**;
com o notch fechado, nada muda.

## 2. O que fica

- Mouse em cima, com música e letra: embaixo da linha da música, um fio e três linhas (anterior, atual em destaque,
  próxima). Trecho sem canto: `♪` no lugar da atual.
- × no canto: tira a letra desta música e o Vitral lembra disso. Desligar e ligar a opção traz todas de volta.
- Sem letra, instrumental, sem internet, na prévia do Spotify, desligada: o cartão é o de hoje, sem aviso nem vão.
- Avisos, perguntas e pedidos do Claude não mudam: só há cartão fora deles.
- Configurações: "Letra da música no notch", **desligada de fábrica** (recomendação minha), com o texto "Ao passar o
  mouse, envia o nome da música, o artista, o álbum e a duração ao LRCLIB, um serviço gratuito de fora.".

## 3. De onde vem

LRCLIB (`https://lrclib.net/docs.md`): sem conta nem chave; `GET /api/get` (título, artista, álbum, duração ±2 s) e
`GET /api/search` (até 20). Pede `User-Agent` com nome, versão e página: `Vitral/<versão>
(https://github.com/gustavomartens-cpu/vitral)`. Perto de 90 pedidos por minuto; em 429 é obrigatório respeitar
`Retry-After`. A licença das letras não é informada.

Prova de 01/01/2027, 36 músicas (24 brasileiras, 12 estrangeiras): as 35 cantadas têm letra com tempo (32 no `get`, 3
pela busca), a instrumental veio marcada, nenhuma trocada pelo acordo com outros registros da mesma música. Vídeo,
receita, podcast, anúncio, duração errada e artista errado: 404. São músicas conhecidas; as raras devem falhar mais.

- **Só pede com o mouse em cima** e a opção ligada; nada sai do PC pelas músicas que ele não olhou.
- **Spotify** sempre; outro app só quando o Windows informa o **álbum** (o título de um vídeo comum não sai do PC).
- Precisa de título, artista e duração entre 30 s e 15 min (fora: anúncio, podcast).
- Letra só na memória, as 20 últimas músicas; nada no disco, no repositório, nos testes ou no instalador.
- Falha de rede: espera 60 s (ou o `Retry-After`) antes de pedir de novo.

## 4. A música certa

Aceita o registro com o mesmo título (sem acento, sem "Remastered", "Ao Vivo", "Live", "feat."), o mesmo primeiro
artista e duração a até 3 s; entre vários, a menor diferença. Recusa letra que passa do fim da música. A duração separa
a versão ao vivo da de estúdio.

## 5. Sincronia e consumo

- Posição = a lida pelo Windows + o tempo desde a leitura, se tocando (a conta da barra de progresso).
- Um despertador de um tiro para a próxima linha, só com o mouse em cima e tocando. Pausa, avanço e troca refazem a
  conta quando o Windows avisa.
- Na troca, título e tempo chegam separados: o pedido espera 400 ms de sossego, e o título novo com o tempo da música
  anterior não vale. Com a letra na tela, o lugar dela fica guardado (até 3 s), para o cartão não fechar na troca.

## 6. Abordagens

1. **Buscar com o mouse em cima** (escolhida): menos dados enviados, zero trabalho com o notch fechado. Custo: no
   primeiro olhar o cartão cresce uns 0,3 s depois.
2. Buscar a cada troca de música: sempre pronta, mas envia tudo o que ele ouve.
3. Linha também no notch fechado: descartada pelo Gustavo.

## 7. Fora do escopo

Palavra por palavra, tradução, letra sem tempo, acerto manual do atraso, cópia em disco.
