'use strict'
const $ = selector => document.querySelector(selector)
const all = selector => [...document.querySelectorAll(selector)]
function select(buttons, index) {
  buttons.forEach((button, i) => button.setAttribute('aria-pressed', i === index ? 'true' : 'false'))
}
const landscapes = all('.landscapes button')
const scenes = all('.views picture')
$('.hero').dataset.scene = 0
landscapes.forEach((button, index) => button.addEventListener('click', () => {
  select(landscapes, index)
  scenes.forEach((picture, i) => picture.classList.toggle('current', i === index))
  $('.hero').dataset.scene = index
  $('#sceneIndex').textContent = '0' + (index + 1) + ' / 03'
  $('#sceneName').textContent = button.getAttribute('aria-label')
}))

const tabs = all('.tabs button')
const gallery = [
  ['只留需要的应用', '把学习软件拖到专注台，设好时长。常用的应用、任务和风景，可以一起保存成方案。'],
  ['安排这一周', '给考试周多留点时间，假期把目标调低。每轮专注会累积到对应任务，计划完成时自动勾选。'],
  ['左边听课，右边记笔记', '从专注页打开两个学习应用，右键悬浮条就能分屏。对半、六四、上下或平铺，结束后可还原窗口。'],
  ['每一轮，都有记录', '用圆环看这一周学了什么，切到时间线重读复盘。也可以按科目搜索，把学习记录备份到自己手里。']
]
const shot = $('#shot img')
let slide = 0
function show(i) {
  slide = (i + tabs.length) % tabs.length
  select(tabs, slide)
  $('#count').textContent = '0' + (slide + 1) + '　/　04'
  $('#shotTitle').textContent = gallery[slide][0]
  $('#shotDesc').textContent = gallery[slide][1]
  shot.alt = '静屿 · ' + tabs[slide].textContent
  shot.src = 'assets/' + tabs[slide].dataset.image + '.png'
}
tabs.forEach((button, index) => button.addEventListener('click', () => show(index)))
$('#prev').addEventListener('click', () => show(slide - 1))
$('#next').addEventListener('click', () => show(slide + 1))
const viewer = $('#viewer')
$('#shot').addEventListener('click', () => {
  const big = viewer.querySelector('img')
  big.src = shot.src
  big.alt = shot.alt
  viewer.showModal()
  viewer.scrollTo(0, 0)
})
viewer.addEventListener('click', event => { if (event.target === viewer) viewer.close() })

// One round in memory. Nothing is saved, and the desktop app is never invoked.
const modes = [
  [25, 2, '背一段课文，休息 5 分钟。下一轮开始前，由你再次确认。'],
  [60, 1, '写报告或推导公式时，本轮自动切到极简界面。结束后恢复原来的外观。'],
  [30, 1, '从零开始正计时，到达目标后自动结束。复盘时记下页码，明天接着读。'],
  [20, 3, '前 17 分钟集中做题，最后 3 分钟提醒检查。改短时长时，检查时间也会缩短。'],
  [45, 1, '先打开播放器，再打开笔记软件。桌面版会把两个可调整大小的窗口左右分屏。'],
  [10, 1, '每天练一点，完成时自动打卡。复盘时可以看到自己连续坚持了多少天。']
]
let mode = 0
let startTime = 0
let used = 0
let interval = null
const choices = all('.kinds button')
const pad = n => String(n).padStart(2, '0')
function drawClock() {
  const max = modes[mode][0] * 60
  const elapsed = used + (interval === null ? 0 : Math.max(0, Date.now() - startTime))
  const seconds = Math.min(max, Math.floor(elapsed / 1000))
  const clock = mode === 2 ? seconds : max - seconds
  $('#clock').textContent = pad(Math.floor(clock / 60)) + ':' + pad(clock % 60)
  $('#clock').dateTime = 'PT' + clock + 'S'
  $('#hand').style.strokeDashoffset = 100 * (1 - clock / max)
  $('#modeLabel').textContent = seconds >= max ? '本轮完成' : mode === 3 && clock <= 180 ? '检查答案' : choices[mode].textContent.trim()
  if (seconds === max) {
    clearInterval(interval)
    interval = null
    used = 0
  }
  $('#toggle use').setAttribute('href', interval === null ? '#play' : '#pause')
  $('#toggle span').textContent = interval !== null ? '暂停体验' : used ? '继续体验' : seconds >= max ? '再来一轮' : '开始体验'
}
function reset() {
  clearInterval(interval)
  interval = null
  used = 0
  drawClock()
}
choices.forEach((button, i) => button.addEventListener('click', () => {
  if (mode === i) return
  mode = i
  select(choices, i)
  const [minutes, rounds, description] = modes[i]
  $('#duration').textContent = minutes + ' 分钟' + (rounds > 1 ? ' × ' + rounds + ' 轮' : '')
  $('#reason').textContent = description
  reset()
}))
$('#toggle').addEventListener('click', () => {
  if (interval === null) {
    startTime = Date.now()
    interval = setInterval(drawClock, 250)
  } else {
    clearInterval(interval)
    interval = null
    used += Math.max(0, Date.now() - startTime)
  }
  drawClock()
})
$('#reset').addEventListener('click', reset)
document.addEventListener('visibilitychange', () => { if (!document.hidden && interval !== null) drawClock() })
drawClock()
