// Para os testes que usam só um pedaço do app.js: as funções da dock (0.28) com ela desligada e a ilha no formato de sempre.
module.exports = `function dockLigada(){return false} function caixaNaDock(){return null} function medirDock(){} function aplicarDock(){} function naDock(){return false} function dockLeva(){return false} function dockTem(){return false} function dockVao(){return 3} function dockBase(){return 3} function falta(){return 0}
var ilhaVol=false; function ilhaFecharVol(){} function pecaNaIlha(x){return x.on} function cartaoBateria(){return ''}
var DOCK_LEVA={},dockEl=null,NOTCH=null; function dockCfg(){return {alt:56,modo:'reservar'}}
function notch(){return config.formato==='notch'} function notchTemMais(){return false} function formatoReal(){return config.formato} function presa(){return config.formato==='barra'||notch()}
function modoIlha(){return notch()?'porCima':config.modoIlha||'reservar'} function mouseExpande(){return config.modelo==='compacta'&&config.mouseCompleta!==false}\n`;
